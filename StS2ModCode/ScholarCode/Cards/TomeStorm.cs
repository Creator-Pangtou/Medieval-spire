using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Hooks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

using MedievalSpire.CardEffects;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 书卷风暴（Tome Storm）——罕见攻击：0 费。
/// **造成 15（18）点伤害。你的手牌每有一张空位，这张牌的伤害就降低 2 点。**
///
/// 伤害 = CalculationBase(15) + ExtraDamage(2) × 负空位数（升级 +3 抬基础值）；
/// 空位 = 手牌上限（含满腹经纶，走 MaxHandSizePatch）− 手牌数——打出后这张牌已离手，
/// 所以卡面也按"自己不在手"计算（Pile == Hand 时减 1）。
/// 与精确切击一样保留有符号的计算结果，让原版在力量等修正后处理伤害下限。
/// </summary>
public sealed class TomeStorm : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(15m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, target) => -EmptySlots(card, target))
    ];

    public TomeStorm()
        : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay)
            .Targeting(target)
            .Volley(Motif.Storm, EmptySlots(this, null))
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(3m);

    /// <summary>当前空位数（`Calculate = CalculationBase + ExtraDamage(2) × 负空位数`）。</summary>
    private static decimal EmptySlots(CardModel card, Creature? _)
    {
        if (card.IsCanonical) return 0m;
        if (card.Owner is not { } owner || owner.PlayerCombatState is null) return 0m;

        int maxHand = MaxHandSizePatch.GetMaxHandSize(owner, CardPile.MaxCardsInHand);
        int handCount = PileType.Hand.GetPile(owner).Cards.Count;
        if (card.Pile?.Type == PileType.Hand)
        {
            handCount -= 1;
        }

        return Math.Max(0, maxHand - Math.Max(0, handCount));
    }
}
