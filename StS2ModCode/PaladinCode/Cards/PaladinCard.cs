using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils; // Pool 特性
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 圣骑士**所有**卡牌的共同基类：卡图路径 + 卡池归属 + 攻击起手式
/// （`#if BETA` 的版本差异只收在这里，与盗贼/吟游同一纪律）。
///
/// 卡图规格：卡面图与大图均为 25:19 横图（1000x760；500x380 也可，会被缩放）。
/// 路径约定：<c>PaladinMod/images/card_portraits/{卡牌名小写}.png</c>，
/// 大图在 <c>big/</c> 下——文件名取自卡牌 Id 的 Entry（自动转小写）。
/// 本轮骨架还没有卡图：StringExtensions 会打日志并回退到占位图 card.png / big/card.png，
/// **卡面显示空白但不影响玩**。补卡图见 arts/make_card_art.py。
///
/// `[Pool]` 的 `AttributeUsage(Inherited = true)`：子类自动继承本池，
/// 所以**所有**圣骑士卡（含未来的 token）默认都归 <see cref="PaladinCardPool"/>；
/// 若将来要做无色工具牌，必须另建一个不带本特性的并列基类（照盗贼 ThiefTool 的做法）。
/// </summary>
[Pool(typeof(PaladinCardPool))]
public abstract class PaladinCard(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true)
    : CustomCardModel(cost, type, rarity, target, showInCardLibrary)
{
    public override string CustomPortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();

    public override string PortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override string BetaPortraitPath =>
        $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    /// <summary>
    /// "从这张牌打出的攻击"的统一起手式。
    ///
    /// 存在的唯一理由：**0.111 的 <c>FromCard</c> 多了一个 <c>CardPlay</c> 参数**
    /// （0.107 是单参 —— 已对照 refs/default-v0.107.1/sts2.xml 与 refs/beta-v0.111.0/sts2.xml 核实）。
    /// 全模组的攻击都走这里，参数差异就只在这一个地方处理。
    ///
    /// 用法：<c>await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(t).Execute(ctx);</c>
    /// </summary>
    protected AttackCommand Attack(decimal damagePerHit, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damagePerHit);
#if BETA
        return command.FromCard(this, cardPlay);
#else
        return command.FromCard(this);
#endif
    }

    /// <summary>同上，但打的是随战斗状态动态计算的伤害（<see cref="CalculatedDamageVar"/>）。</summary>
    protected AttackCommand Attack(CalculatedDamageVar damage, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damage);
#if BETA
        return command.FromCard(this, cardPlay);
#else
        return command.FromCard(this);
#endif
    }

    /// <summary>
    /// 「荣耀」关键词的悬停说明 —— 卡面或描述里**提到荣耀**的卡，把它放进 <c>ExtraHoverTips</c>。
    /// （声明进 <c>CanonicalKeywords</c> 的牌会自动挂，不需要这个。）
    /// </summary>
    protected static IHoverTip GloryTip => HoverTipFactory.FromKeyword(PaladinKeywords.Glory);

    /// <summary>
    /// 本体「休息处」的静态悬浮。`StaticHoverTip` 枚举没有 RoomRest，所以直接取
    /// <c>static_hover_tips</c> 表里的键（本体地图悬停也是这么用的）。
    /// </summary>
    protected static IHoverTip RestSiteTip => new HoverTip(
        new LocString("static_hover_tips", "ROOM_REST.title"),
        new LocString("static_hover_tips", "ROOM_REST.description"));

    /// <summary>本体「金币」的静态悬浮（<c>MONEY_POUCH</c>，本体金币栏同款）。</summary>
    protected static IHoverTip GoldTip => new HoverTip(
        new LocString("static_hover_tips", "MONEY_POUCH.title"),
        new LocString("static_hover_tips", "MONEY_POUCH.description"));

    /// <summary>本体「卡牌奖励」的静态悬浮。</summary>
    protected static IHoverTip CardRewardTip => HoverTipFactory.Static(StaticHoverTip.CardReward);

    /// <summary>
    /// 「遗物奖励」的悬浮：本体没有对应的静态键，走本模组的 <c>vow_ui</c> 表
    /// （该表在 MainFile 里注册）。
    /// </summary>
    protected static IHoverTip RelicRewardTip => new HoverTip(
        new LocString("vow_ui", "RELIC_REWARD.title"),
        new LocString("vow_ui", "RELIC_REWARD.description"));

    /// <summary>地图上的「? 房间」悬浮。</summary>
    protected static IHoverTip UnknownRoomTip => new HoverTip(
        new LocString("vow_ui", "UNKNOWN_ROOM.title"),
        new LocString("vow_ui", "UNKNOWN_ROOM.description"));
}
