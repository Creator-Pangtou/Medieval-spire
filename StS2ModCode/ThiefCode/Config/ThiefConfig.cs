using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;   // Assembly（判断角色来自哪个程序集）
using BaseLib.Config.UI;
using StS2Mod.StS2ModCode;
using BaseLib.Config;
using Godot;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Config;

/// <summary>
/// 本模组的配置（BaseLib 的 Mod Configuration 页面里多出一栏）。
///
/// 两部分：
///  · 五个角色的开关（瘟疫医生 / 吟游诗人 / 盗贼 / 圣骑士 / 学者）——见
///    <see cref="CharacterToggles"/> 与 <see cref="SetupCharacterToggleUI"/>；
///  · **逐个角色勾选"允许盗贼取用哪些角色的卡牌"**。
/// 取消勾选的角色，其卡牌不再出现在盗贼的任何跨颜色来源里（开局偷池 / 手法 / 千面 / 复用 …，判据见
/// <see cref="StealFilter"/>）。**默认：本体角色 + 本模组角色勾选；第三方角色与本体「愚者」不勾选**
/// （愚者是 0.113 新增的本体角色，作者 2026-11-14 要求默认不偷）。
///
/// ## 三条实现约定
///  · 存储的是**被屏蔽**的角色（`DisabledCharacters`，逗号分隔的 entry）。空串 = 全允许：
///    没动过设置的老玩家行为完全不变，新装的角色 mod 也会自动放行。
///  · 该属性标 <see cref="ConfigHideInUI"/> —— 它照常**存读**，但不生成自动行；
///    真正的行是 <see cref="SetupConfigUI"/> 里**按运行时角色列表动态生成**的
///    （BaseLib 的自动 UI 只认"编译期存在的静态属性"，十几个角色各来一个属性不可能）。
///  · 全是动态行 → 基类的 `_hasVisibleSettings` 是 false，必须自己声明在模组列表里可见。
///
/// 配置文件：`<user data>/mod_configs/StS2Mod.cfg`（文件名取自根命名空间，两棵树共用一份）。
/// 模组列表里的显示名走 `settings_ui.json` 的 `STS2MOD.mod_title`。
/// </summary>
internal partial class ThiefConfig : SimpleModConfig
{
    // Local presentation only. Never include this in character registration or combat decisions.
    public static bool EnableCardEffects { get; set; } = true;

    /// <summary>被屏蔽的角色 entry（逗号分隔）。空 = 全允许。</summary>
    [ConfigHideInUI]
    public static string DisabledCharacters { get; set; } = "";

    /// <summary>
    /// 我们已经"见过"的第三方角色（entry 逗号分隔，隐藏项、**持久化**）。
    /// 见 <see cref="EnsureDefaultBlocklist"/>：没见过的第三方角色（新装的角色 mod 的角色）
    /// 会被自动加进屏蔽表；见过的一律不动 —— 玩家特意勾上的角色不能被我们按回去。
    /// **本体「愚者」（FOOL）也记在这里**：默认屏蔽只播一次，玩家取消勾选后不再按回去。
    /// </summary>
    [ConfigHideInUI]
    public static string SeenThirdParty { get; set; } = "";

    /// <summary>
    /// 曾经作为**第三方角色 mod** 被默认屏蔽、后来并入本模组的角色 entry（隐藏项）。
    /// 2026-11-11：圣骑士（PaladinMod）并入 Medieval Spire——它在合并前被
    /// <see cref="EnsureDefaultBlocklist"/> 当作第三方自动写进了屏蔽表，而那段逻辑只会"加"不会"减"；
    /// 不迁移的话，老配置里盗贼永远偷不到圣骑士的牌。
    /// </summary>
    private static readonly string[] MergedIntoOurs = ["STS2MOD-PALADIN"];

    /// <summary>
    /// 本体 **v0.113 新增的角色「愚者」**（`MegaCrit.Sts2.Core.Models.Characters.Fool`，entry `FOOL`）。
    /// 它属于本体程序集，<see cref="IsVanillaOrOurs"/> 会放行；但作者 2026-11-14 要求
    /// **盗贼默认不偷它的牌**。走与第三方相同的"见过才不碰"机制：没见过的 FOOL 写进屏蔽表，
    /// 玩家在设置里取消勾选后 `seen` 里已有 FOOL，不会被按回去。
    /// </summary>
    private const string FoolEntry = "FOOL";

    /// <summary>
    /// 合并迁移是否已执行（隐藏项、**持久化**）。只跑一次：迁移完再把玩家手动取消勾选的圣骑士
    /// 按回勾选，就不是"默认"而是抢玩家的设置了。
    /// </summary>
    [ConfigHideInUI]
    public static bool MergedUnblockDone { get; set; }

    /// <summary>
    /// **学者**的合并迁移是否已执行（隐藏项、**持久化**）。
    /// 学者 2026-11-30 并入本模组，合并前它是**独立的第三方 mod**（ScholarMod，entry 同样是
    /// `STS2MOD-SCHOLAR`），老玩家的配置里早被 <see cref="EnsureDefaultBlocklist"/> 当作第三方
    /// 写进了屏蔽表；而 <see cref="MergedUnblockDone"/> 那批（圣骑士）已经跑过了，必须用独立标志
    /// 再补跑一次。只跑一次：迁完玩家手动取消勾选的学者不会被按回来。
    /// </summary>
    [ConfigHideInUI]
    public static bool ScholarUnblockDone { get; set; }

    // 跟随学者的迁移规则，只处理曾被识别为独立模组的驯兽师一次。
    [ConfigHideInUI]
    public static bool TrainerUnblockDone { get; set; }

    /// <summary>
    /// 保证**屏蔽表的新默认口径**生效：**只勾选本体角色与本模组角色，其它模组（第三方角色 mod）
    /// 的角色默认不勾选**（作者 2026-10-13 要求）；**本体「愚者」例外地也默认不勾选**
    /// （作者 2026-11-14 要求，见 <see cref="FoolEntry"/>）。
    ///
    /// 判据用**程序集**、不用名字也不看 entry 前缀：本体角色在游戏自己的程序集里、
    /// 本模组六个角色在本模组程序集里，**其余一律算第三方**。
    ///
    /// 用"**见过与否**"来播（<see cref="SeenThirdParty"/>）：每次启动/进设置页时，
    /// 凡是**没见过的第三方角色**一律加进屏蔽表（= 新装的角色 mod 也默认不勾选 ✓），
    /// 而**见过的**一个都不碰 —— 玩家把某个第三方角色特意勾上（= 从屏蔽表里去掉）之后，
    /// 后续启动不会被按回去 ✓。默认配置（首次）时"见过"是空的 → 现有第三方角色全部被屏蔽 ✓。
    ///
    /// 时机：进设置页前（<see cref="SetupConfigUI"/>，否则首次看到的是旧勾选）、
    /// 以及每局开始时（<see cref="StealFilter.ResetForRun"/>，必须早于 Bake 读配置）。
    /// **模型库还没加载完就别播**（`ModelDb.AllCharacters` 为空）→ 直接返回、什么都不记，下次再试。
    /// </summary>
    public static void EnsureDefaultBlocklist()
    {
        if (!ModelDb.AllCharacters.Any()) return;   // 太早：模型库还没加载好

        HashSet<string> seen = Split(SeenThirdParty);
        HashSet<string> blocked = Split(DisabledCharacters);
        bool dirty = false;

        // ── 一次性合并迁移（2026-11-11）────────────────────────────────────────
        // 合并进本模组之前，这些角色被上面的"第三方默认屏蔽"写进了屏蔽表；现在它们属于本模组，
        // 默认口径应该是**允许**。只跑一次（MergedUnblockDone），之后玩家手动取消勾选不会被按回来。
        if (!MergedUnblockDone)
        {
            List<string> unblocked = [];
            foreach (string entry in MergedIntoOurs)
            {
                if (blocked.Remove(entry)) unblocked.Add(entry);
                seen.Remove(entry);   // 不再是第三方，别在"见过"里占位
            }

            MergedUnblockDone = true;
            dirty = true;
            if (unblocked.Count > 0)
            {
                MainFile.Logger.Info($"[{MainFile.ModId}] 盗贼偷取池：合并迁移，解除对已并入本模组角色的默认屏蔽："
                    + string.Join(",", unblocked.OrderBy(e => e, StringComparer.Ordinal)));
            }
        }

        // ── 一次性合并迁移：学者（2026-11-30 并入 Medieval Spire）──────────────────
        // 学者合并前是独立第三方 mod（ScholarMod，entry 同为 STS2MOD-SCHOLAR），老配置里仍被
        // "第三方默认屏蔽"挡着；MergedUnblockDone 早已为 true（圣骑士那批跑过了），必须用独立标志补跑。
        // **seen 里的记录不清**：万一玩家还留着旧版独立学者 mod（第三方程序集里同名角色被扫到），
        // seen 有记录就不会被当成"新面孔"重新屏蔽；没被扫到时这条记录也只是无害的字符串。
        if (!ScholarUnblockDone)
        {
            bool unblocked = blocked.Remove("STS2MOD-SCHOLAR");

            ScholarUnblockDone = true;
            dirty = true;
            if (unblocked)
            {
                MainFile.Logger.Info($"[{MainFile.ModId}] 盗贼偷取池：学者并入迁移，解除对 STS2MOD-SCHOLAR 的默认屏蔽");
            }
        }

        if (!TrainerUnblockDone && EnableTrainer)
        {
            if (seen.Contains(CharacterToggles.TrainerEntry)) blocked.Remove(CharacterToggles.TrainerEntry);
            TrainerUnblockDone = true;
            dirty = true;
        }

        List<CharacterModel> thirdParty = SelectableCharacters()
            .Where(character => !IsVanillaOrOurs(character))
            .ToList();

        List<string> newlyBlocked = [];
        foreach (CharacterModel character in thirdParty)
        {
            string entry = character.Id.Entry;
            if (!seen.Contains(entry) && blocked.Add(entry)) newlyBlocked.Add(entry);   // 新面孔 → 默认不勾选
            seen.Add(entry);
        }

        // ── 本体「愚者」默认不偷（2026-11-14 作者要求）──────────────────────────
        // 它虽然是本体角色、会被 IsVanillaOrOurs 放行，但按与第三方相同的"见过才不碰"规则处理：
        // 没见过的 FOOL 写进屏蔽表；玩家取消勾选后 seen 已含 FOOL，不会被按回去。
        // 老版本（0.107 等）没有这个角色 → 不写配置，免得给 stable 留一条无意义条目。
        bool foolNewlyBlocked = false;
        if (ModelDb.AllCharacters.Any(c =>
                string.Equals(c.Id.Entry, FoolEntry, StringComparison.OrdinalIgnoreCase)))
        {
            if (!seen.Contains(FoolEntry) && blocked.Add(FoolEntry)) foolNewlyBlocked = true;
            seen.Add(FoolEntry);
        }

        if (newlyBlocked.Count > 0 || foolNewlyBlocked) dirty = true;
        if (!dirty) return;   // 什么都没动 → 不写不改（免得每次启动都白存一次盘、白发一次变更事件）

        SeenThirdParty = string.Join(",", seen.OrderBy(e => e, StringComparer.Ordinal));
        DisabledCharacters = string.Join(",", blocked.OrderBy(e => e, StringComparer.Ordinal));
        if (newlyBlocked.Count > 0)
        {
            MainFile.Logger.Info($"[{MainFile.ModId}] 盗贼偷取池：第三方角色默认不勾选，本次新屏蔽："
                + string.Join(",", newlyBlocked.OrderBy(e => e, StringComparer.Ordinal)));
        }

        if (foolNewlyBlocked)
        {
            MainFile.Logger.Info($"[{MainFile.ModId}] 盗贼偷取池：本体角色「愚者」默认不勾选");
        }

        PersistConfig();
    }

    /// <summary>逗号分隔串 → 集合（忽略空项与大小写）。</summary>
    private static HashSet<string> Split(string? raw) =>
        new((raw ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 本体角色（游戏程序集）或本模组角色（本模组程序集）→ 默认允许被偷；
    /// 其余（第三方模组）默认屏蔽。
    /// </summary>
    private static bool IsVanillaOrOurs(CharacterModel character)
    {
        Assembly assembly = character.GetType().Assembly;
        return assembly == typeof(CharacterModel).Assembly   // 本体（sts2.dll）
            || assembly == typeof(MainFile).Assembly;        // 本模组
    }

    /// <summary>把静态属性写回配置文件（与勾选框同一条路：去抖保存 + 三个变更事件）。</summary>
    private static void PersistConfig()
    {
        if (ModConfigRegistry.Get<ThiefConfig>() is not { } config) return;

        config.SaveDebounced();
        config.Changed();
        config.ConfigReloaded();
    }

    public ThiefConfig()
    {
        //玩家点"恢复默认"、或从别处 Load 时也要让运行时缓存跟上。
        OnConfigReloaded += StealFilter.NotifyConfigChanged;
    }

    /// <summary>动态行对基类不可见（见类注释），必须自己声明。</summary>
    public override bool VisibleInModList() => true;

    /// <summary>
    /// **重写「恢复默认」**（2026-10-21 国外玩家报：点默认后所有勾选框全勾上、但实际仍只允许本体+本模组；
    /// 之后随便取消一个勾选，就会变成"所有角色 mod 都能偷"）。
    ///
    /// 根因：BaseLib 的 `RestoreDefaultsNoConfirm` 会把**所有**配置属性重置为"声明默认值"——
    /// 本设置存的是**被屏蔽**的角色，空串 = **全允许**，这跟我们的默认口径（只允许本体 + 本模组，
    /// 第三方角色默认不勾选）**正好相反**。于是点默认后配置变成"谁都不屏蔽"（UI 全勾），
    /// 而行为要等下一局 `EnsureDefaultBlocklist` 才按默认口径把第三方重新屏蔽——两边脱节；
    /// 此时随便取消一个勾选，`SetLocalEntryAllowed` 会把"全勾只差这一个"整串写回 → 第三方全放行。
    ///
    /// 修法：先让 BaseLib 照常重置（将来新增的属性自动适用），然后**把我们的默认口径重播一遍**：
    /// 清空"见过"与屏蔽表 → 所有第三方重新算"新面孔"并被屏蔽（→ 写盘 + 刷新勾选框）。
    /// </summary>
    protected override void RestoreDefaultsNoConfirm()
    {
        base.RestoreDefaultsNoConfirm();

        // 空串 = 全允许，不是本设置的"默认"——重置后自己再播默认口径。
        SeenThirdParty = "";
        DisabledCharacters = "";
        EnsureDefaultBlocklist();   // 重新播默认口径（第三方 + 本体愚者默认不勾选）；有改动才写盘 + 发变更事件
    }

    public override void SetupConfigUI(Control optionContainer)
    {
        try
        {
            //先播默认屏蔽表（第三方角色默认不勾选；新装的角色 mod 也一样），再按结果建行 —— 首次进设置页看到的就是默认态。
            EnsureDefaultBlocklist();

            var effects = typeof(ThiefConfig).GetProperty(nameof(EnableCardEffects))!;
            var effectsRow = new NConfigOptionRow(ModPrefix, effects.Name,
                CreateRawLabelControl(GetLabelText(effects.Name), 20), CreateRawTickboxControl(effects));
            effectsRow.AddCustomHoverTip(null, ModPrefix + "ENABLE_CARD_EFFECTS.hover.desc");
            optionContainer.AddChild(effectsRow);

            SetupCharacterToggleUI(optionContainer);

            optionContainer.AddChild(CreateSectionHeader("StealSources"));            // STS2MOD-STEAL_SOURCES.title
            optionContainer.AddChild(CreateRawLabelControl(GetLabelText("StealSourcesHint"), 20));

            int rows = 0;
            foreach (CharacterModel character in SelectableCharacters())
            {
                //角色名直接用本体 characters 表的标题（本体角色会显示 The Ironclad / 故障机器人…），
                //模组角色显示各自标题 —— 我们不用为它们写任何本地化。
                Control label = CreateRawLabelControl(character.Title.GetFormattedText(), 20);
                var tickbox = new NStealSourceTickbox(character.Id.Entry);
                var row = new NConfigOptionRow(ModPrefix, character.Id.Entry, label, tickbox);
                row.AddCustomHoverTip(null, ModPrefix + "STEAL_SOURCES.hover.desc");
                optionContainer.AddChild(row);
                rows++;
            }

            if (rows == 0)
            {
                optionContainer.AddChild(CreateRawLabelControl(GetLabelText("StealSourcesNone"), 20));
            }
        }
        catch (Exception e)
        {
            //配置页炸了不该把设置界面带走：报错 + 兜个"恢复默认"按钮。
            ModConfigLogger.Error($"[{MainFile.ModId}] 盗贼配置页构建失败: {e}");
        }

        AddRestoreDefaultsButton(optionContainer);
        SetupFocusNeighbors(optionContainer);
    }

    /// <summary>
    /// 可选的角色：**与偷取实际会遍历的集合一致**（<see cref="ModelDb.AllCharacterCardPools"/> 就是
    /// `AllCharacters.Select(c => c.CardPool)`），只是把盗贼自己排除掉 —— 不能偷自己。
    ///
    /// 用 `Id.Entry` 排序：与 `CrossPoolInjection` 的池排序同口径，多人对日志时两边顺序一致。
    /// </summary>
    private static IEnumerable<CharacterModel> SelectableCharacters() =>
        ModelDb.AllCharacters
            .Where(c => c is not Thief)
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal);
}
