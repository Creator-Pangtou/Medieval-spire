using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 奉献（Devotion）——普通技能：0 费。
/// 失去 3（4）点生命值，获得 3（4）点能量，消耗。
/// </summary>
public sealed class Devotion : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(3m),
        new EnergyVar(3)
    ];

    public Devotion()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 先失去生命，再获得能量（按设计稿顺序）。
        await CreatureCmd.Damage(
            choiceContext, Owner.Creature, DynamicVars.HpLoss.BaseValue,
            DamageProps.cardHpLoss, Owner.Creature);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.HpLoss.UpgradeValueBy(1m);
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}
