using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 阴影（Shadow）—— 稀有能力：3 费，获得 **2（3）层隐匿**。
///
/// 卡本身只是壳，规则全在 <see cref="StealthPower"/>（层数回合内免疫攻击伤害；你造成的攻击伤害翻倍；
/// 造成攻击伤害或失去生命值时全部失去）。
///
/// ## 它是一张"两用"牌（作者 2026-10-08 给隐匿补了"翻倍"之后的定调）
///  · **不打人** → 它就是纯粹的防护：接下来几回合敌人的攻击全被免疫（中毒那类非攻击伤害照吃，且会破隐）；
///  · **打人** → 兑现一次**翻倍**的攻击，代价是隐匿当场消失。
/// 所以它不是"无脑站场"的 buff，而是"要么苟、要么爆"的抉择 —— 这一点写在关键词里，
/// 玩家 hover 卡面的「隐匿」就能读到完整规则（卡片自己声明了该关键词，hover 自动挂）。
/// </summary>
public sealed class Shadow : ThiefCard
{
    /// <summary>获得的隐匿层数（= 能维持的回合数）：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string StealthKey = "Stealth";

    /// <summary>
    /// 「隐匿」是全局规则型关键词，只有**显式授予它的牌**才挂 tag（与「谋划」挂「预谋」同理）。
    /// 它同时是这张卡 hover 的来源（`CanonicalKeywords` 里的关键词会自动挂 hover）。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ThiefKeywords.Stealth];

    public Shadow()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(StealthKey, 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StealthPower>(
            choiceContext, Owner.Creature, DynamicVars[StealthKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：隐匿 2 → 3 层（设计稿的 `2（3）`）——多维持一个回合。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[StealthKey].UpgradeValueBy(1m);
    }
}
