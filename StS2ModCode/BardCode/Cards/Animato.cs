using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 跃动（Animato）——1 费技能（普通）。
/// 抽 1（2）张牌。如果你有**活力**或**韵律**，各自再多抽一张。
///
/// 两条加成**互相独立**：两种都有就是 +2 张（合计 3（4）张）。
/// 两个状态各自只认"在不在身上"（层数不参与），所以一层和十层抽的一样多。
///
/// 它是本模组唯一一张**读自己身上状态来决定抽牌数**的牌：活力/韵律平时只影响数值，
/// 这张把"你有没有转起来"变成过牌量，接在打完增幅牌之后用最顺——
/// 名字取的是"活泼地"这个速度记号。
///
/// 抽牌走的是 <c>CardPileCmd.Draw</c> 这条真抽牌流程，
/// 所以抽到乐曲牌照常自动打出、抽到魂缚牌照常吃"每回合只能打一张"的限制。
/// </summary>
public sealed class Animato : BardCard
{
    /// <summary>每种状态各多抽几张（固定 1，不随升级变化）。</summary>
    private const int BonusPerStatus = 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public Animato()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int count = DynamicVars.Cards.IntValue;

        if (owner.Creature.GetPower<VigorPower>() is { Amount: > 0 }) count += BonusPerStatus;
        if (owner.Creature.GetPower<CadencePower>() is { Amount: > 0 }) count += BonusPerStatus;

        await CardPileCmd.Draw(choiceContext, count, owner);
    }

    /// <summary>升级：基础抽牌 1 → 2（两种状态的 +1 不变）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
