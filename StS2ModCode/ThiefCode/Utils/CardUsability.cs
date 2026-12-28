using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Cards;
using StS2Mod.ThiefCode.Powers;
using TrainerCards = TrainerMod.Content.Cards;

namespace StS2Mod.ThiefCode.Utils;

/// <summary>
/// **盗贼拿得到、也打得出来的牌** —— 一张"这张别的角色的牌值不值得给盗贼"的判据。
///
/// 用途有两处，都要过这一道：
///  1. 盗贼自己那些**跨颜色取牌**的效果（顺手牵羊 / 一掷千金 / 手法 / 闪身 / 豪赌 / 偷梁换柱 /
///     随机应变 / 模仿大师 / 千面）—— 候选清单在抽之前先 <see cref="WhereUsable"/>；
///  2. 测试期的跨池注入（`Testing/CrossPoolInjection`）。
///
/// ## 为什么要有它
/// 别的角色的牌里有相当一部分**盗贼根本打不出来**：缺专属资源、缺前提、或者整类机制不存在。
/// 抽到手里就是一张死牌 —— 玩家还得多花一次"转化/移除"去处理它。
///
/// ## 四条判据（前三条都是**机制判据**，本体将来新增同类牌自动挡住，不用回来补名字）
///  · **需要辉星**（储君的专属资源）：`CurrentStarCost` / `HasStarCostX` —— 这正是引擎自己
///    "这张牌要不要花辉星"的判据（卡牌持有物就是用它们决定显不显示星费）。盗贼身上没有星，
///    打出去只会弹「没有足够的辉星」。**创世纪**也靠这条之外的点名（见下）——它是产星的，
///    自身不花星，但对盗贼毫无意义；
///  · **需要奥斯提在场**（亡灵契约师）：`TargetType.Osty` —— 枚举注释原文
///    "Targets the local player's Osty"。没有奥斯提就没有合法目标，打不出来；
///  · **奇巧**（静默猎手的机制）：`CardKeyword.Sly` —— 盗贼没有那套触发链，整类剔除；
///  · **点名**：<see cref="BannedEntries"/>；
///  · **玩家屏蔽**（2026-10-12 新增）：玩家在模组配置里取消勾选的角色，整族不给（见 <see cref="StealFilter"/>）——
///    这条**按玩家**取（一次查询的"取牌人"由调用点传入），多人下两个盗贼各按各的勾选。
///
/// ⚠️ 这条判据**不改稀有度、不改池归属**，只回答"能不能给" —— 所以调用方拿到它之后，
/// 各自原来的稀有度/类型/`CanBeGeneratedInCombat` 过滤照旧要写（那些是各自的闸，含义不同）。
///
/// ⚠️ 允许把候选筛空：所有调用点都必须自己处理"筛完没牌"的情况（本工程的既有做法是
/// 记一条警告然后这张牌当白板，**不能弹空选择屏**——空列表会让选择屏 softlock）。
/// </summary>
public static class CardUsability
{
    // 使用模型类型判定，不依赖抽取时的战场、队友或本地化文本。
    internal static bool IsExcludedTrainerCard(CardModel card) => card is
        TrainerCards.ChooseBeast or TrainerCards.SpurBeast // 爱抚、适者生存、特训、鞭策
        or TrainerCards.Pursuit or TrainerCards.FeedBeasts or TrainerCards.InspireTrainer
        or TrainerCards.NatureTrainer or TrainerCards.ReflexTrainer or TrainerCards.ExcitementTrainer
        or TrainerCards.SwiftOrders or TrainerCards.StoneToss or TrainerCards.PrimalWildness
        // 额外排除可独立打出、但不纳入盗贼偷取池的牌。
        or TrainerCards.Advance or TrainerCards.FollowUpTrainer or TrainerCards.GuardMaster
        or TrainerCards.LeadPackTrainer or TrainerCards.FeastTrainer or TrainerCards.TakeCoverTrainer
        or TrainerCards.RoarTrainer;

    /// <summary>这张牌给<paramref name="owner"/>这位盗贼有没有意义（能不能真的打出来）。</summary>
    /// <param name="owner">
    /// **取牌的那位玩家**（不是牌的拥有者）。跨颜色来源按玩家算候选集，所以玩家屏蔽表要按人取
    /// （见 <see cref="StealFilter"/>：多人下两个盗贼各按各的勾选）。传 null 时按"全体并集"保守处理，
    /// 单机与"没有归属玩家的池查询"都落到这条。
    /// </param>
    public static bool IsUsableByThief(CardModel card, Player? owner)
    {
        // 仅过滤跨角色取牌，不影响驯兽师自己的卡池。
        if (IsExcludedTrainerCard(card)) return false;

        //储君：要花辉星的牌（盗贼没有这条资源）。
        if (card.CurrentStarCost > 0 || card.HasStarCostX) return false;

        //亡灵契约师：要奥斯提在场的牌 —— 两条一起判（2026-10-10 补第二条）：
        //  · `TargetType.Osty`：**以奥斯提为目标**的（"要打奥斯提"）；
        //  · `CardTag.OstyAttack`：本体自己给"由奥斯提出手"的牌打的标签（碎骨/重压等）。
        //    只判 TargetType 会漏掉它们 —— 作者就是先撞到碎骨、再撞到钙化/重压，才把这一族清干净。
        if (card.TargetType == TargetType.Osty) return false;
        if (card.Tags.Contains(CardTag.OstyAttack)) return false;

        //静默猎手：奇巧牌。
        if (card.Keywords.Contains(CardKeyword.Sly)) return false;

        //永久不可打出的展示/任务牌（2026-11-11 圣骑士并入后新增）：
        //圣骑士职业池里有一批**正常稀有度（Common/Uncommon/Rare）但 `Unplayable`** 的卡
        //（矢志不渝/永不停歇/找寻方向/信仰不灭/不可阻挡/忍受苦痛 …）——它们不是誓约牌、
        //稀有度闸和 `CanBeGeneratedInCombat` 闸都拦不住（「顺手牵羊」等站点只筛稀有度）。
        //按关键词判而不是点名：别的角色将来有同类牌会自动挡住。
        if (card.Keywords.Contains(CardKeyword.Unplayable)) return false;

        //玩家在模组配置里**整个角色**屏蔽掉的（2026-10-12 新增，见 StealFilter）。
        //放在点名表之前：它更便宜（一次集合查询），且是"整族"判据。
        if (StealFilter.IsCardBlocked(card, owner)) return false;

        //点名剔除。
        return !BannedEntries.Contains(card.Id.Entry, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 跨池候选先过滤再按 ID 排序，消除角色与卡牌注册顺序的影响：`pools.SelectMany(...).WhereUsable(Owner)` —— 免得每张牌各写一遍 lambda。
    /// ⚠️ **每个调用点都要把"取牌的玩家"传进来**，别图省事传 null（那就退回全体并集的保守口径了）。
    /// </summary>
    public static IEnumerable<CardModel> WhereUsable(this IEnumerable<CardModel> cards, Player? owner)
        => MedievalCardPool.InStableOrder(cards.Where(card => IsUsableByThief(card, owner)));

    /// <summary>
    /// **跨颜色取牌只该拿普通 / 罕见 / 稀有** —— 与本体自己"随机造牌/变化"的口径一致
    /// （`CardFactory.FilterForCombat` 排除 Basic / Ancient / Event；这里额外把 Token 也排掉：
    /// 本体的过滤**不排除 Token**，而职业池里是可以挂 Token 卡的）。
    ///
    /// ⚠️ **这条不能并进 <see cref="IsUsableByThief"/>**：千面（`ThousandFaces`）是**故意**只从
    /// 先古卡里挑的，并进去会把它的候选清空。
    ///
    /// 2026-10-08 作者实机踩到：闪身（`ThiefSidestep`）变化出了**琶音**（吟游的先古卡）。
    /// 原因是它**自己筛**候选（"能获得格挡 + 可生成"）然后直接 `CreateCard`，
    /// 而本体那套排除先古/基础/事件的过滤只写在 `CardFactory.GetDistinctForCombat` 里 ——
    /// 自己筛的站点必须自己补这一条。凡是不走 `CardFactory` 的候选链，都要挂 <see cref="WhereRewardable"/>。
    /// </summary>
    public static bool IsRewardRarity(CardModel card)
        => card.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare;

    /// <summary>跨池候选先过滤再按 ID 排序，消除角色与卡牌注册顺序的影响：`.WhereRewardable()`（见 <see cref="IsRewardRarity"/>）。</summary>
    public static IEnumerable<CardModel> WhereRewardable(this IEnumerable<CardModel> cards)
        => cards.Where(IsRewardRarity);

    /// <summary>
    /// **「非黑色」的唯一判据** —— 非盗贼卡池的牌（含无色）。
    ///
    /// 判据在模组里**只写这一处**，全部调用点：变装 / 思索 / 翻找 / 黑夜使者 / 盗亦有道 / 应有尽有 /
    /// 技巧的加成 / 幸运币（遗物）/ 千面（候选先古卡）/ 潜伏一击（减费计数）。**新写"非黑色"判断时
    /// 一律调它**，别在某处重新拼一遍——2026-10-11 作者踩到的两次漏网，都是自写的等价写法：
    /// 「幸运币」的 <c>card.Pool == 盗贼卡池</c>、「千面」的 <c>card.Pool != 盗贼卡池</c>。
    ///
    /// ## 先古牌「夜之化身」会改写这条判据
    /// 挂着 <see cref="NightIncarnatePower"/> 时**所有牌都视为非黑色** —— 连盗贼自己的黑色牌也算。
    /// 所以这是一个"按持有者的全局规则"，必须由这里统一读：分散在各处的 `card is not ThiefCard`
    /// 写法会把这个效果漏掉一半。
    ///
    /// ⚠️ **「其他颜色」（<see cref="Keywords.ThiefKeywords.OtherColor"/>）不是这条判据** ——
    /// 它是"非**本职业**卡池、不含无色"，与"非黑色（含无色）"是两个词（如「复用」）。
    /// 夜之化身改写的只有"非黑色"。
    /// </summary>
    public static bool IsNonBlack(CardModel? card, Creature? owner)
        => card is not null
           && (HasNightIncarnate(owner) || card is not ThiefCard);

    /// <summary>持有者身上有没有「夜之化身」（见 <see cref="IsNonBlack"/>）。</summary>
    public static bool HasNightIncarnate(Creature? owner)
        => owner?.GetPower<NightIncarnatePower>() is not null;

    /// <summary>
    /// 点名剔除（entry 口径：本体牌是裸名，模组牌自带前缀）。作者 2026-10-08 指定，两批：
    ///
    /// **储君（REGENT）**—— 除了上面"要花辉星"那条机制判据，这几张是**围绕君王之剑/星运转**、
    /// 自身不花星但对盗贼完全是白板的：
    ///  · `GENESIS` 创世纪 —— 每回合产星；
    ///  · `BLACK_HOLE` 黑洞 —— 花/得星时造成伤害（盗贼永远不花也不得星）；
    ///  · `CHILD_OF_THE_STARS` 群星之子 —— 每花费一点星获得格挡；
    ///  · `PARRY` 招架 / `SWORD_SAGE` 剑圣 —— 都改**君王之剑**（盗贼没有那把剑）。
    ///  · `HIDDEN_CACHE` 隐秘藏品 —— 只给辉星（盗贼没有辉星体系，2026-10-31 作者补点）。
    ///
    /// **故障机器人（DEFECT）**：
    ///  · `BARRAGE` 弹幕齐射 / `CAPACITOR` 扩容 —— 都依赖充能球（盗贼没有球）；
    ///  · `DEFRAGMENT` 碎片整理（"获得 X 点集中"）—— 集中只对充能球有意义，盗贼拿了是纯白板。
    ///
    /// **亡灵契约师（Necrobinder）的整族奥斯提牌**（2026-10-10 作者要求清干净）。
    /// 上面两条机制判据（`TargetType.Osty` + `CardTag.OstyAttack`）能盖住"打奥斯提/由奥斯提出手"的那些，
    /// 剩下的**围绕奥斯提运转但两者都不带**的，只能点名：
    ///  · `CALCIFY` 钙化（能力：奥斯提的攻击额外造成伤害）、`BONE_FLUTE` 骨笛（奥斯提攻击时给格挡）
    ///    —— 它们是"强化奥斯提"的挂件，盗贼没有奥斯提，拿了就是白板；
    ///  · 其余整族（FETCH / HIGH_FIVE / NECRO_MASTERY / POKE / PROTECTOR / SACRIFICE / SIC_EM / SNAP /
    ///    SPUR / SQUEEZE / SWEEPING_GAZE / UNLEASH）—— 每一张的文本都直接以奥斯提为主语或前提。
    ///  ⓘ **`SUMMON_DYNAMIC` / `SUMMON_STATIC`（召唤奥斯提）刻意不挡**：它们是**造**出奥斯提的牌、
    ///    本身不需要它在场，作者 2026-10-10 明确"召唤的卡可以不踢出"。
    ///  ⚠️ 这张清单是**扫本体英文描述里出现 "Osty" 的卡**得来的（英文那份里名字就是 Osty，不依赖中文排版）；
    ///     本体将来加新的奥斯提牌时，重新跑一遍同样的扫描即可。
    ///
    /// **2026-10-11 作者点名的三张**——都是"机制判据盖不住"的类型：它们自己**不参与**那套机制，
    /// 而是**把机制发给别人**，所以上面三条"看牌本身"的判据一条都拦不到：
    ///  · `STORM` 雷暴（故障机器人，1 费能力）：每次打出能力牌**生成**闪电充能球 ——
    ///    与 BARRAGE/CAPACITOR 不同，它既不花球也不需要球（机制判据拦的是"要球"）；盗贼没有球，纯白板；
    ///  · `MASTER_PLANNER` 谋划专家（静默猎手，2 费能力）：技能牌打出时**获得奇巧** ——
    ///    机制判据拦的是"这张牌**带着**奇巧"（`CardKeyword.Sly`），授予型的拦不到；
    ///  · `SENTRY_MODE` 哨卫模式（亡灵契约师，2 费能力）：每回合把一张**扫荡凝视**加入手牌 ——
    ///    扫荡凝视（`SWEEPING_GAZE`）本身已在名单里，这条补的是"发牌的那张"，否则等于给一张白板。
    ///
    /// **2026-10-12 作者又点了一批**——同样是"围着别家专属资源转、机制判据拦不到"的牌：
    ///
    /// 故障机器人的**充能球**系（盗贼没有球；上面三条机制判据只管"要花辉星 / 要奥斯提 / 带奇巧"）：
    ///  · `HAILSTORM` 冰雹风暴（回合结束时若有冰霜球则全体造伤）、`THUNDER` 雷霆（激发闪电球时造伤）、
    ///    `LOOP` 循环（回合开始激发最右侧球的被动）、`COOLANT` 冷却剂（每个**不同**的球给格挡）、
    ///    `COMPILE_DRIVER` 编译冲击（每个不同的球抽 1 张）、`TRASH_TO_TREASURE` 化废为宝（生成状态牌时引导球）、
    ///    `SMOKESTACK` 烟囱（生成状态牌时全体造伤 —— 盗贼也几乎生不出状态牌）、
    ///    **`SYNCHRONIZE` 同步**（2026-10-12 作者补点：本回合每个**不同**的球给 X 点集中 —— 与 `DEFRAGMENT`
    ///    同族，集中本身只对球有意义，盗贼没有球）。
    ///
    /// 亡灵契约师的**灵魂 / 灾厄**系（它除了奥斯提还有这两套资源，盗贼一样没有）：
    ///  · `SHROUD` 厄运之衣（施加灾厄时获得格挡）、`HAUNT` 纠缠（打出灵魂时随机敌人失去生命）、
    ///    `DEVOUR_LIFE` 吞噬生命（打出灵魂时召唤奥斯提）、`SPIRIT_OF_ASH` 灰烬之灵（打出虚无牌时获得格挡）。
    ///
    /// **本家（同一个模组里的另两个角色）**——跨颜色取牌该拿"别家角色"的牌；
    /// 自家这两位的牌，要么依赖本家专属资源、要么围着本家体系转，给盗贼基本就是白板：
    ///
    /// 瘟疫医生（2026-10-12 作者又点了 3 张：病症加重 / 血铠 / 疫苗）：
    ///  · `STS2MOD-SUPPURATE_TO_BLOOD` 化脓为血；
    ///  · `STS2MOD-ENDORPHINS` 内啡肽 / `STS2MOD-REFINEMENT` 精益求精；
    ///  · `STS2MOD-VACCINE` 疫苗（获得疫病时转成力量/敏捷 —— 盗贼根本不会获得疫病，纯白板）；
    ///  · `STS2MOD-BLOOD_ARMOR` 血铠（每层让你**回复生命**时获得等量格挡）。
    /// （2026-12-02 删卡「病症加重」后，它的点名条目已从名单移除。）
    ///
    /// 吟游诗人（2026-10-12 作者点名 8 张 + 2026-10-30 迸发重做后补入 1 张 ——
    /// 全部围着吟游**自己那套**转：升调/降调、韵律、乐曲、回声、落幕）：
    ///  · `STS2MOD-FORTE` 强音（升调）、`STS2MOD-SUSTAIN` 延音（生成琴音，盗贼没有吟游衍生牌体系）、
    ///    `STS2MOD-VARIATIONS` 变奏曲（升调/降调 → 回合末活力/韵律；效果对调后仍禁）、
    ///    `STS2MOD-SURGE` 迸发（重做后只强化琴音；盗贼没有琴音，纯白板）、
    ///    `STS2MOD-AEOLIAN` 天籁（乐曲）、
    ///    `STS2MOD-UNCEASING` 不绝（韵律）、`STS2MOD-CONDUCTOR` 指挥（韵律）、
    ///    `STS2MOD-LINGERING_ECHO` 余音绕梁（回声）、
    ///    `STS2MOD-CANON` 卡农（回合开始回放上一回合最后一张**落幕**牌 —— 盗贼一张落幕牌都没有）。
    /// </summary>
    private static readonly string[] BannedEntries =
    [
        "GENESIS",
        "BLACK_HOLE",
        "CHILD_OF_THE_STARS",
        "PARRY",
        "SWORD_SAGE",
        // 2026-10-31 点名：隐秘藏品（只给辉星，盗贼没有辉星体系）
        "HIDDEN_CACHE",
        "BARRAGE",
        "CAPACITOR",
        "DEFRAGMENT",
        "STORM",            // 雷暴：生成闪电球（不是"要球"，机制判据拦不到，见上面的说明）
        // 2026-10-12 点名：充能球系（同上）
        "HAILSTORM",
        "THUNDER",
        "LOOP",
        "COOLANT",
        "COMPILE_DRIVER",
        "TRASH_TO_TREASURE",
        "SMOKESTACK",
        "SYNCHRONIZE",      // 同步：每个不同的球给集中（与 DEFRAGMENT 同族，2026-10-12 作者补点）
        // 亡灵契约师：整族奥斯提牌（机制判据盖不住的那部分，见上面的说明）
        "BONE_SHARDS",
        "CALCIFY",
        "BONE_FLUTE",
        // 2026-10-12 点名：灵魂 / 灾厄系（亡灵的另两套资源）
        "SHROUD",
        "HAUNT",
        "DEVOUR_LIFE",
        "SPIRIT_OF_ASH",
        "FETCH",
        "FLATTEN",
        "HIGH_FIVE",
        "NECRO_MASTERY",
        "POKE",
        "PROTECTOR",
        "SACRIFICE",
        "SIC_EM",
        "SNAP",
        "SPUR",
        "SQUEEZE",
        "SWEEPING_GAZE",
        "UNLEASH",
        // 2026-10-11 点名：授予型/发牌型（机制判据盖不住，见上面的说明）
        "MASTER_PLANNER",   // 谋划专家：技能牌获得奇巧
        "SENTRY_MODE",      // 哨卫模式：每回合发一张扫荡凝视
        "STS2MOD-SUPPURATE_TO_BLOOD",
        "STS2MOD-ENDORPHINS",
        "STS2MOD-REFINEMENT",
        // 2026-10-12 点名：瘟疫医生（疫病 / 回血体系）
        "STS2MOD-VACCINE",
        "STS2MOD-BLOOD_ARMOR",
        // 2026-10-12 点名：吟游诗人（升调/降调、韵律、乐曲、回声、落幕 —— 盗贼都没有那套）
        "STS2MOD-FORTE",
        "STS2MOD-SUSTAIN",
        "STS2MOD-VARIATIONS",
        "STS2MOD-AEOLIAN",
        "STS2MOD-UNCEASING",
        "STS2MOD-CANON",
        "STS2MOD-CONDUCTOR",
        "STS2MOD-LINGERING_ECHO",
        "STS2MOD-SURGE",    // 迸发（2026-10-30 重做）：只强化琴音，盗贼没有琴音 → 纯白板
    ];
}
