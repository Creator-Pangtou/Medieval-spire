using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using StS2Mod.StS2ModCode.Patches;
using StS2Mod.StS2ModCode.Extensions;
using MegaCrit.Sts2.Core.Modding;

namespace StS2Mod.StS2ModCode;

/// <summary>
/// 模组入口类。游戏通过 [ModInitializer] 特性找到并调用 Initialize()。
/// 推荐把代码放在 StS2ModCode 中、资源放在 StS2Mod/ 文件夹（与官方模板一致）。
/// </summary>
[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    /// <summary>模组 ID：必须与 StS2Mod.json 中的 "id" 一致。也用作资源路径前缀。</summary>
    public const string ModId = "StS2Mod";

    /// <summary>资源根路径：res://StS2Mod（对应项目里的 StS2Mod/ 文件夹）。</summary>
    public const string ResPath = $"res://{ModId}";

    /// <summary>日志器：在游戏日志/控制台输出。</summary>
    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } =
        new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public static void Initialize()
    {
        var assembly = Assembly.GetExecutingAssembly();

        //注册自定义本地化表：localization/<lang>/events.json（色彩哲学家事件的瘟疫医生选项文案）。
        BaseLib.Utils.CustomLocTableManager.Register("events");

        //注册 settings_ui 本地化表：STS2MOD.mod_title 让 Mod Configuration 界面显示 "Plague" 而非 "StS2Mod"。
        BaseLib.Utils.CustomLocTableManager.Register("settings_ui");

        //注册 rest_site_ui 本地化表：休息处自定义选项文案（RestSiteOption.Title 固定查该表 OPTION_<ID>.name/.description）。
        BaseLib.Utils.CustomLocTableManager.Register("rest_site_ui");

        //注册 aura_ui 本地化表：圣骑士光环牌堆小球的 title/description、空堆气泡、详情页说明、剩余回合文案。
        BaseLib.Utils.CustomLocTableManager.Register("aura_ui");

        //注册 vow_ui 本地化表：圣骑士誓言牌「遗物奖励」hover（本体没有对应的静态悬浮键）。
        BaseLib.Utils.CustomLocTableManager.Register("vow_ui");

        //注册香料本地化表：localization/<lang>/spices.json（香料标题/效果句/行拼接模板）。
        BaseLib.Utils.CustomLocTableManager.Register("spices");

        //注册 card_modifiers 本地化表：localization/<lang>/card_modifiers.json。
        //BaseLib 只自动挂"模型类别"对应的表，这张是自建表（CardModifier.GetLoc() 固定查它）。
        //⚠️ 不注册的后果是卡面描述下面多印一串键名（殒命暗影 2026-10-06 实机踩到）。
        //并入盗贼后由本文件统管（盗贼原 MainFile 已删）。
        BaseLib.Utils.CustomLocTableManager.Register("card_modifiers");

        //注册盗贼的模组配置：Mod Configuration 界面里多出「Medieval Spire」一栏，
        //内容是**动态生成**的"允许盗贼取用哪些角色的卡牌"勾选清单（见 ThiefCode/Config/）。
        //配置文件名取自根命名空间 → <user data>/mod_configs/StS2Mod.cfg（两棵树共用一份）。
        BaseLib.Config.ModConfigRegistry.Register(ModId, new StS2Mod.ThiefCode.Config.ThiefConfig());

        //注册玩家级香料存档：JSON 序列化类型 + Player 附加数据（收藏/装备，升级替换后保留）。
        //必须在任何存档动作前执行；内部注册 List<ModelId>、SpiceSaveData 对象类型与
        //ExtendedSaveHandlers<Player, SerializablePlayer> 玩家附加数据（id = sts2mod.spices）。
        StS2Mod.StS2ModCode.Spices.SpiceSaveRegistration.RegisterAll();

        //注册「允许盗贼取用哪些角色卡牌」的**本局冻结表**存档：同一套 ExtendedSave 玩家附加数据
        //（id = sts2mod.stealfilter，JSON 进存档、联机随 run 状态下发）。见 StealFilterSave 的类注释
        //——两人联机分叉事故（2026-10-12）的修复：屏蔽表不再读本地配置+异步广播，改成本局冻结。
        StS2Mod.ThiefCode.Utils.StealFilterSave.RegisterAll();

        //注册黑雾（盗贼稀有药水）的"逃离楼层"记账：同一套 ExtendedSave 玩家附加数据
        //（id = sts2mod.escapedcombat）。存它只为堵住"逃完存盘退出再读档就能领回奖励"那个口子
        //——战斗结束时本体紧接着就 SaveRun，而重进那间已结束的战斗房会再问一次要不要给奖励。
        StS2Mod.ThiefCode.Utils.EscapedCombatSave.RegisterAll();

        //注册「寻觅」待发奖励张数的玩家附加存档（id = sts2mod.seekreward）。
        //战斗结束 → 奖励界面之间可能存档退出；纯静态账本读档就没了（2026-10-22 玩家报「SL 后额外奖励消失」）。
        StS2Mod.ThiefCode.Utils.SeekRewards.RegisterAll();

        //注册圣骑士「找寻方向」的待发遗物账本（玩家附加存档，id = sts2mod.paladin.seekdirection；
        //跨房间/存档/联机。PaladinRunStartPatch 负责新局清空）。
        StS2Mod.PaladinCode.Utils.SeekDirectionRewards.RegisterAll();

        //注册香料掉落自定义奖励（RewardType 键 + 反序列化；幂等，必须在任何存档/重建前）。
        StS2Mod.StS2ModCode.Spices.SpiceDropReward.RegisterSelf();

        //⚠️ **强制这些 SavedSpireField 在此刻就初始化注册**（2026-10-21 多人状态分叉的根因）：
        //   BaseLib 在 LatePostInit() 末尾会把"此前已注册的"字段**按名字排序**；
        //   **晚注册的字段只能追加在列表末尾** —— 而静态字段是惰性初始化的：
        //   `PracticeMastery.Practiced` 原先要等第一次渲染卡面描述才初始化，两端谁先渲染不同 →
        //   注册顺序不同 → 卡牌存档里 Props 的字段顺序不同 → 状态校验和不同（实测其余状态逐字节一致，
        //   只差 `CardModel_Practiced` 与第三方模组 `CardModel_Nanoka.vision-gem` 的先后）。
        //   主动摸一下，让它们与其它模组的早期字段一起被排序，两端顺序就确定了。
        _ = StS2Mod.StS2ModCode.Patches.PracticeMastery.Practiced;
        _ = StS2Mod.StS2ModCode.Powers.PreparationPower.MarkedTurn;
        _ = StS2Mod.StS2ModCode.Powers.LayeredDefensesPower.MasteryGrowth;

        //自己登记自定义场景转换（能量计数器/休息处/商人）——不依赖 BaseLib 挂在 ModelDb.Preload 的
        //postfix：别的 mod 让 Preload 抛异常时它会被跳过，我们的场景就会留成裸节点（详见该方法注释）。
        StS2Mod.StS2ModCode.Character.PlagueDoctor.RegisterCustomSceneConversions();
        StS2Mod.BardCode.Character.Bard.RegisterCustomSceneConversions();
        StS2Mod.ThiefCode.Character.Thief.RegisterCustomSceneConversions();
        StS2Mod.PaladinCode.Character.Paladin.RegisterCustomSceneConversions();
        StS2Mod.ScholarCode.Character.Scholar.RegisterCustomSceneConversions();

        //把本程序集里带 [ScriptPath] 的自定义 Godot 节点类注册进 Godot 的脚本表。
        //光环球 NAuraPileButton 是**代码 new 出来**的自定义 Node，不注册就只会得到一个空 Control
        //（表现为「光环堆不出现」；装了 RitsuLib 时它会替所有模组做，所以只在没装的环境暴露）。
        //游戏只注册主程序集、BaseLib 只注册它自己那份 → 必须自己调。
        try
        {
            Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(assembly);
            Logger.Info($"[{ModId}] 已注册本程序集的自定义 Godot 脚本类");
        }
        catch (Exception e)
        {
            Logger.Warn($"[{ModId}] LookupScriptsInAssembly failed: {e.Message}");
        }

        // 应用本程序集内所有 Harmony 补丁。
        //
        // ⚠️ **必须逐类挂载、各自兜异常，不能用 harmony.PatchAll(assembly)**（2026-09-27 踩过）：
        // `PatchAll` 是"**任何一个补丁类**的目标解析不出来就抛异常中断"的——那一下会让
        // **本模组所有补丁连坐失效**，而模组照样能加载、游戏照样能玩，表现是"一堆机制静默失灵"
        // （不绝不挡活力、卡面提示不亮、费用补丁不生效…），光看日志只有一行 ERROR 很容易漏。
        // 当时的原因：`[HarmonyPatch(typeof(CardModel), "AfterCardDrawnEarly")]` —— 方法其实**声明在
        // AbstractModel 上**，能编译（C# 认继承成员）但运行时解析不到（详见 MelodyAutoPlayPatch 注释）。
        // 改成逐类 try/catch 后：坏掉的只有那一个补丁，其余照常，且失败会**点名**打印。
        bool trainerEnabled = StS2Mod.ThiefCode.Config.ThiefConfig.EnableTrainer;
        if (trainerEnabled)
        {
            global::TrainerMod.Content.Trainer.RegisterEnergyCounter();
            global::TrainerMod.Content.Relics.BeastRecruitReward.Register();
        }
        var harmony = new Harmony(ModId);
        var broken = new List<string>();
        foreach (Type type in assembly.GetTypes())
        {
            if (!trainerEnabled && type.Namespace?.StartsWith("TrainerMod.", StringComparison.Ordinal) == true) continue;
            bool isPatchClass = type.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0
                || type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                       .Any(m => m.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0);
            if (!isPatchClass) continue;

            try
            {
                new PatchClassProcessor(harmony, type).Patch();
            }
            catch (Exception e)
            {
                broken.Add($"{type.Name}: {e.GetBaseException().Message}");
            }
        }

        // 恐惧模式（0.113+）的运行时兼容补丁：0.111 没有 Dread 接口，内部会跳过。
        DreadCompat.Apply(harmony);
        // 确认所有模组补丁挂载成功（打印每个被 patch 方法的完整签名）。
        var patchedMethods = harmony.GetPatchedMethods().ToList();
        global::TrainerMod.Patches.CommandDiagnostics.Check(trainerEnabled, patchedMethods);
        foreach (var m in patchedMethods)
        {
            Logger.Info($"[StS2Mod] patched: {m.DeclaringType?.Name}.{m.Name}");
        }
        Logger.Info($"[StS2Mod] 共 {patchedMethods.Count} 个 patch 方法，{broken.Count} 个补丁类挂载失败");
        foreach (string b in broken)
        {
            Logger.Error($"[StS2Mod] 补丁类挂载失败（该机制不会生效）: {b}");
        }

        LogPortraitProbe();
        global::MedievalSpire.CardEffects.Bootstrap.Initialize();

        Logger.Info($"{ModId} 加载完成");
    }

    /// <summary>
    /// 卡面自检：第三方安卓移植（STS2Mobile 兼容层）上出现过「卡图全丢」的报告，
    /// 这行日志用来判断贴图在那台设备上到底能不能被引擎解析：
    ///   - FileAccess.FileExists ：原始 png 在不在（pck 是否真的挂上了）
    ///   - ResourceLoader.Exists：.import → .ctex 的重映射能不能解析
    ///   - 加载出的宽高         ：拿不到纹理就说明是设备/端口侧的资源管线问题
    /// 探两张（普通卡面 + big/ 大图）。
    /// </summary>
    private static void LogPortraitProbe()
    {
        // 2026-11-11：big/ 已与普通卡面去重删除；第二个探针改为走 BigCardImagePath 的解析结果，
        // 去重后应当 == 普通卡面路径（若不等，说明 big/ 里有独立大图）。
        string basePath = ResPath + "/images/card_portraits/voodoo_doll.png";
        string bigPath = "voodoo_doll.png".BigCardImagePath();
        foreach ((string label, string probe) in new[]
                 {
                     ("普通卡面", basePath),
                     ("大图解析", bigPath)
                 })
        {
            try
            {
                bool fileExists = Godot.FileAccess.FileExists(probe);
                bool resExists = ResourceLoader.Exists(probe);
                var tex = ResourceLoader.Load<Texture2D>(probe, null, ResourceLoader.CacheMode.Reuse);
                Logger.Info($"[StS2Mod] 卡面自检[{label}] {probe}: 文件={(fileExists ? "有" : "无")} "
                            + $"资源={(resExists ? "有" : "无")} 加载={(tex != null ? $"{tex.GetWidth()}x{tex.GetHeight()}" : "null")}");
            }
            catch (System.Exception e)
            {
                Logger.Warn($"[StS2Mod] 卡面自检[{label}]异常 {probe}: {e.Message}");
            }
        }

        Logger.Info($"[StS2Mod] 大图回退到普通卡面: {bigPath == basePath}");
    }
}
