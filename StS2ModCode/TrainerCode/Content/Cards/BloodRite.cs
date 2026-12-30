using MedievalSpire.CardEffects.Trainer;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace TrainerMod.Content.Cards;

public sealed class BloodRite : TrainerCard
{
    public override Task BeforeCombatStart()
    {
        CrimsonCue.Warm(this);
        return base.BeforeCombatStart();
    }

    public BloodRite() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }
    // Dropping on the slot targets its beast; this skill never enters the command slot.
    public override bool CanTargetOwnBeast => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override string FallbackPortraitPath =>
        ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/devour_life.tres");
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Anyone, HoverTipFactory.FromPower<StrengthPower>(), HoverTipFactory.FromPower<DexterityPower>()];

    internal bool CanSelect(Creature? target) =>
        target is { IsAlive: true } && Owner.Creature.CombatState is { } combat
        && (combat.Allies.Contains(target) || combat.Enemies.Contains(target));

    internal static int HealthLoss(int currentHp) => currentHp / 4;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target || !CanSelect(target)) return;
        CrimsonCue.Hit(this, target);
        int loss = HealthLoss(target.CurrentHp);
        if (loss > 0)
        {
            const ValueProp props = ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move;
            await CreatureCmd.Damage(choiceContext, target, loss, props, Owner.Creature, this, cardPlay);
        }
        if (!target.IsAlive) return;
        await PowerCmd.Apply<StrengthPower>(choiceContext, target, 3m, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, target, 3m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}
