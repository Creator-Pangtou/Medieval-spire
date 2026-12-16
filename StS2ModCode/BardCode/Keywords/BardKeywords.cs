using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace StS2Mod.BardCode.Keywords;

/// <summary>
/// 吟游诗人的自定义卡牌关键词：升调 / 降调 / 落幕。
///
/// 本地化 key = 命名空间首段大写 + "-" + 字段名转 SCREAMING_SNAKE，
/// 即 STS2MOD-UPBEAT.title / .description（见 localization/{zhs,eng}/card_keywords.json）。
/// 刻意用单词名（Upbeat/Downbeat/Finale）保证转换无歧义。
///
/// 不自动往描述追加文本——卡牌描述里用 [gold]升调[/gold] 手动放置金色关键词字样，
/// hover 仍然关联到此处的 card_keywords 说明。
/// </summary>
public class BardKeywords
{
    /// <summary>
    /// 升调：如果这张牌的费用比该玩家打出的上一张牌更高，则触发额外效果。
    /// 判定由 RefrainPower（连奏）追踪的"上一张牌费用"提供。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Upbeat;

    /// <summary>
    /// 降调：与升调相反——费用比上一张牌更低时触发额外效果。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Downbeat;

    /// <summary>
    /// 落幕：如果打出时剩余能量恰好等于这张牌的费用，则触发额外效果。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Finale;

    /// <summary>
    /// 乐曲：抽到这张牌时立刻自动打出（不支付能量）。
    ///
    /// 与升调/降调/落幕不同，它不是"结算时判定一次"的效果，而是**牌自己的行为**——
    /// 所以实现在 <see cref="Cards.BardCard.AfterCardDrawnEarly"/> 里，不需要配套 power。
    /// 参照游戏本体的地狱狂徒（HellraiserPower.AfterCardDrawnEarly → CardCmd.AutoPlay）。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Melody;

    /// <summary>
    /// 回声：打出这张牌后，它回到手牌，而不是进弃牌堆。
    ///
    /// 实现在 <see cref="Cards.BardCard.GetResultPileTypeForCardPlay"/>——覆写**结算后去哪一堆**，
    /// 参照游戏本体的「粒子墙（ParticleWall）」。它同样是"牌自己的行为"，不需要配套 power。
    ///
    /// 附带一条**费用保底**：费用永不低于 1 点（见 BardCard.TryModifyEnergyCostInCombatLate）。
    /// 没有它的话，被减到 0 费的回声牌能零成本无限反复打出。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Echo;
}
