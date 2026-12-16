using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using StS2Mod.ThiefCode.Character;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 茶艺大师（TeaMaster）的**盗贼专属**版本（2026-10-31 作者设计）：
///  · 初始描述在原版文案后追加一行「作为一名盗贼，面对如此奸商，你下定决心要顺走他200块钱。」；
///  · 三个选项照旧（骨茶 50 / 余烬茶 150 / 无礼之茶），但每个选项在付完钱、拿到茶之后，
///    额外偷回 <see cref="StolenGold"/> 金币（净收益 = 200 − 原价；无礼之茶白拿 200）。
///    选项**标题**沿用原版（骨茶 / 余烬茶 / 无礼之茶），**说明**换成我们自己的键，
///    多写一句「顺走 200 金币」；金币不足时的「锁定」选项保持原版文案。
///
/// ## 为什么描述要整段另存一份
/// <c>LocString</c> 的 raw text 运行时不可拼接（GetRawText / GetFormattedText 都不是 virtual），
/// 所以盗贼版把「原版全文 + 追加行」另存为 <see cref="DescriptionKey"/>。
/// 原版文案若随游戏更新变了，这里要同步（原版键：TEA_MASTER.pages.INITIAL.description）。
///
/// ## 选项为什么自己重建
/// 原版三个选项的 OnChosen 是 TeaMaster 的 private 方法，外面拿不到、也包不住；
/// 所以用同一个本地化键重建 EventOption，处理器自己重演原版效果（扣钱 / 拿茶）再补金币。
/// <c>SetEventFinished</c> 是 protected，用反射调用（0.107.1 / 0.111 签名一致：一个 LocString）。
///
/// ## 安全网
/// 任何一步失败（反射拿不到方法、本地化键缺失、选项构造异常）都**回退原版**——
/// 宁可盗贼版不生效，也不能把事件卡死（色彩哲学家事件踩过「选项键缺失 → EventOption NRE →
/// 事件一个选项都没有」的坑）。判据见 <see cref="CanRun"/>。
///
/// ## 多人确定性（不会分叉）
/// · **行为分支只看同步状态**：是否是盗贼看 `Owner.Character`、锁定态看 `Owner.Gold`，
///   两者都在 run state 里、两端一致；没有任何 RNG、没有 `LocalContext`、没有本地设置。
/// · **本地化只影响显示**：`CanRun` 不检查本地化键；缺键时描述/选项说明回退原版文案，
///   选项的处理器与金币效果不变 → 即使 pck 状态异常，两端行为仍一致。
/// · **加入房间时的强制约束**：游戏按「模组 id-版本」逐一比对 gameplay-relevant mods，
///   不一致直接拒绝加入；游戏版本也要求完全一致 ⇒ 两端的补丁代码与反射目标必然一致。
/// · **执行时机一致**：TeaMaster 是非共享事件，选项索引经 `OptionIndexChosenMessage` 广播后，
///   每个客户端都会对同一玩家的事件实例执行同一个 handler（顺序同为：扣钱 → 偷 200 → 拿茶 → 结束页）。
/// · 描述替换/选项重排都发生在 `BeginEvent` 的同步流程里，两端对每个玩家实例各算一次、结果相同。
/// </summary>
internal static class TeaMasterThiefVariant
{
    /// <summary>盗贼版初始描述（原版全文 + 追加行）的本地化键（events 表）。</summary>
    internal const string DescriptionKey = "STS2MOD-TEA_MASTER.pages.INITIAL.description";

    /// <summary>每个选项额外偷回的金币（作者 2026-10-31 指定）。</summary>
    private const decimal StolenGold = 200m;

    private const string BoneTeaKey = "TEA_MASTER.pages.INITIAL.options.BONE_TEA";
    private const string BoneTeaLockedKey = "TEA_MASTER.pages.INITIAL.options.BONE_TEA_LOCKED";
    private const string EmberTeaKey = "TEA_MASTER.pages.INITIAL.options.EMBER_TEA";
    private const string EmberTeaLockedKey = "TEA_MASTER.pages.INITIAL.options.EMBER_TEA_LOCKED";
    private const string DiscourtesyKey = "TEA_MASTER.pages.INITIAL.options.TEA_OF_DISCOURTESY";
    private const string BoneTeaDescKey = "STS2MOD-TEA_MASTER.pages.INITIAL.options.BONE_TEA.description";
    private const string EmberTeaDescKey = "STS2MOD-TEA_MASTER.pages.INITIAL.options.EMBER_TEA.description";
    private const string DiscourtesyDescKey = "STS2MOD-TEA_MASTER.pages.INITIAL.options.TEA_OF_DISCOURTESY.description";
    private const string DonePageKey = "TEA_MASTER.pages.DONE.description";
    private const string DiscourtesyPageKey = "TEA_MASTER.pages.TEA_OF_DISCOURTESY.description";

    private static readonly MethodInfo? _setEventFinished =
        AccessTools.Method(typeof(EventModel), "SetEventFinished", new[] { typeof(LocString) });

    /// <summary>
    /// 反射句柄已就绪。
    ///
    /// ⚠️ **这里刻意不检查本地化**：行为分支只允许依赖「同步过的 run 状态」（角色 / 金币）。
    /// 本地化键是否加载成功只影响**显示**——缺键时 <see cref="MakeOption"/> 回退原版文案；
    /// 绝不能让"这一端有没有翻译 / pck 版本"变成两端选项行为不同的理由（多人分叉红线）。
    /// </summary>
    internal static bool CanRun => _setEventFinished != null;

    /// <summary>该事件实例是不是盗贼的（典范实例 Owner 为 null，天然返回 false）。</summary>
    internal static bool IsThiefOwner(EventModel e) => e.Owner?.Character is Thief;

    /// <summary>重建三个选项：键与悬停同原版，处理器换成"原版效果 + 偷 <see cref="StolenGold"/>"。</summary>
    internal static IReadOnlyList<EventOption> Build(TeaMaster e)
    {
        Player owner = e.Owner!;
        decimal boneCost = e.DynamicVars["BoneTeaCost"].BaseValue;
        decimal emberCost = e.DynamicVars["EmberTeaCost"].BaseValue;

        List<EventOption> options = new(3);

        options.Add((decimal)owner.Gold >= boneCost
            ? MakeOption(e, () => BoneTea(e), BoneTeaKey, BoneTeaDescKey,
                HoverTipFactory.FromRelicExcludingItself<BoneTea>())
            : new EventOption(e, null, BoneTeaLockedKey));

        options.Add((decimal)owner.Gold >= emberCost
            ? MakeOption(e, () => EmberTea(e), EmberTeaKey, EmberTeaDescKey,
                HoverTipFactory.FromRelicExcludingItself<EmberTea>())
            : new EventOption(e, null, EmberTeaLockedKey));

        options.Add(MakeOption(e, () => TeaOfDiscourtesy(e), DiscourtesyKey, DiscourtesyDescKey,
            HoverTipFactory.FromRelicExcludingItself<TeaOfDiscourtesy>()));

        return options;
    }

    /// <summary>
    /// 用**原版标题** + 我们自己的说明重建选项：说明里额外写明「顺走 200 金币」。
    /// textKey 仍传原版键（历史/调试口径不变）；金币不足的「锁定」选项不走这里、保持原版文案。
    ///
    /// ⚠️ 说明键缺失时**回退原版说明**——只影响显示，处理器与效果完全不变；
    /// 这样两端即使 pck/本地化状态不同，选项的行为也仍然一致（不会分叉）。
    /// </summary>
    private static EventOption MakeOption(TeaMaster e, Func<Task> onChosen, string textKey, string descriptionKey,
        IEnumerable<IHoverTip> tips)
    {
        LocString title = e.GetOptionTitle(textKey)
            ?? throw new InvalidOperationException("茶艺大师选项标题缺失：" + textKey);
        LocString description = LocString.Exists("events", descriptionKey)
            ? new LocString("events", descriptionKey)
            : e.GetOptionDescription(textKey)
              ?? throw new InvalidOperationException("茶艺大师选项说明缺失：" + textKey);
        return new EventOption(e, onChosen, title, description, textKey, tips);
    }

    /// <summary>骨茶：付 50 → 偷 200 → 拿茶 → 原版结束页。</summary>
    private static async Task BoneTea(TeaMaster e)
    {
        Player owner = e.Owner!;
        await PlayerCmd.LoseGold(e.DynamicVars["BoneTeaCost"].BaseValue, owner, GoldLossType.Spent);
        await PlayerCmd.GainGold(StolenGold, owner);
        await RelicCmd.Obtain<BoneTea>(owner);
        Finish(e, DonePageKey);
    }

    /// <summary>余烬茶：付 150 → 偷 200 → 拿茶 → 原版结束页。</summary>
    private static async Task EmberTea(TeaMaster e)
    {
        Player owner = e.Owner!;
        await PlayerCmd.LoseGold(e.DynamicVars["EmberTeaCost"].BaseValue, owner, GoldLossType.Spent);
        await PlayerCmd.GainGold(StolenGold, owner);
        await RelicCmd.Obtain<EmberTea>(owner);
        Finish(e, DonePageKey);
    }

    /// <summary>无礼之茶：偷 200 → 拿茶 → 原版无礼之茶结束页。</summary>
    private static async Task TeaOfDiscourtesy(TeaMaster e)
    {
        Player owner = e.Owner!;
        await PlayerCmd.GainGold(StolenGold, owner);
        await RelicCmd.Obtain<TeaOfDiscourtesy>(owner);
        Finish(e, DiscourtesyPageKey);
    }

    /// <summary>调用 protected 的 SetEventFinished；失败只记日志，别把异常冒进出事件流程。</summary>
    private static void Finish(EventModel e, string pageKey)
    {
        try
        {
            _setEventFinished?.Invoke(e, new object[] { new LocString("events", pageKey) });
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"[StS2Mod] 茶艺大师盗贼版：SetEventFinished 调用失败：{ex}");
        }
    }
}

/// <summary>盗贼进入茶艺大师时替换初始描述；其他角色 / 典范实例原样返回。</summary>
[HarmonyPatch(typeof(EventModel), nameof(EventModel.InitialDescription), MethodType.Getter)]
internal static class TeaMasterThiefDescriptionPatch
{
    [HarmonyPostfix]
    private static void Postfix(EventModel __instance, ref LocString __result)
    {
        try
        {
            if (__instance is not TeaMaster e) return;
            if (!TeaMasterThiefVariant.IsThiefOwner(e) || !TeaMasterThiefVariant.CanRun) return;
            //缺键只影响显示：保留原版描述（行为分支不看本地化）。
            if (!LocString.Exists("events", TeaMasterThiefVariant.DescriptionKey)) return;

            __result = new LocString("events", TeaMasterThiefVariant.DescriptionKey);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[StS2Mod] 茶艺大师盗贼版：描述替换失败，回退原版：{ex.Message}");
        }
    }
}

/// <summary>盗贼进入茶艺大师时替换初始选项（原三款茶 + 每个选项偷 200 金币）。</summary>
[HarmonyPatch(typeof(TeaMaster), "GenerateInitialOptions")]
internal static class TeaMasterThiefOptionsPatch
{
    [HarmonyPostfix]
    private static void Postfix(TeaMaster __instance, ref IReadOnlyList<EventOption> __result)
    {
        try
        {
            if (!TeaMasterThiefVariant.IsThiefOwner(__instance) || !TeaMasterThiefVariant.CanRun) return;

            __result = TeaMasterThiefVariant.Build(__instance);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[StS2Mod] 茶艺大师盗贼版：选项构造失败，回退原版：{ex.Message}");
        }
    }
}
