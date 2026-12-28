using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace TrainerMod.Content.Cards;

public sealed class EmergencyEvasion : TriggerCard
{
    public EmergencyEvasion() : base(3, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<CardKeyword> OtherKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<BufferPower>(1m), new DynamicVar("Threshold", 20m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BufferPower>()];

    protected override string FallbackPortraitPath =>
        ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/defend_necrobinder.tres");

    public override Task BeforeDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        // amount 是本段攻击经强度修正后的伤害。格挡、熊代伤、缓冲均在此钩子之后结算。
        if (target != Owner.Creature || dealer == null || dealer.Side == target.Side
            || !props.IsPoweredAttack() || amount < DynamicVars["Threshold"].BaseValue)
            return Task.CompletedTask;

        return TriggerAsync(choiceContext);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BufferPower>(choiceContext, Owner.Creature,
            DynamicVars["BufferPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["Threshold"].UpgradeValueBy(-4m);
}
