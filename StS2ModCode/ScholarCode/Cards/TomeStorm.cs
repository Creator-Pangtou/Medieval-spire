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
/// 伤害 = CalculationBase(15) + ExtraDamage(-2) × 空位数（升级 +3 抬基础值）；
/// 空位 = 手牌上限（含满腹经纶，走 MaxHandSizePatch）− 手牌数——打出后这张牌已离手，
/// 所以卡面也按"自己不在手"计算（Pile == Hand 时减 1）。
/// 结果钳到 >=0：预览在自定义 CalculatedDamageVar 里钳，实际结算在 OnPlay 里钳。
/// </summary>
public sealed class TomeStorm : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(15m),
        new ExtraDamageVar(-2m),
        new TomeStormDamageVar().WithMultiplier(EmptySlots)
    ];

    public TomeStorm()
        : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        decimal damage = Math.Max(0m, ((CalculatedVar)DynamicVars["CalculatedDamage"]).Calculate(null));
        if (damage <= 0m) return;

        await Attack(damage, cardPlay)
            .Targeting(target)
            .Volley(Motif.Storm, EmptySlots(this, null))
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(3m);

    /// <summary>当前空位数（`Calculate = CalculationBase + ExtraDamage(-2) × 空位数`）。</summary>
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

    /// <summary>预览值钳到 >=0（空位太多时 15−2×空位会变负）。</summary>
    private sealed class TomeStormDamageVar : CalculatedDamageVar
    {
        public TomeStormDamageVar()
            : base(ValueProp.Move)
        {
        }

        public override void UpdateCardPreview(
            CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
        {
            base.UpdateCardPreview(card, previewMode, target, runGlobalHooks);
            if (PreviewValue < 0m) PreviewValue = 0m;
        }
    }
}
