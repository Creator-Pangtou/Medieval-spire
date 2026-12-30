using MedievalSpire.CardEffects.Trainer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

public sealed class AmbushTrainer() : ClawCommand(CardRarity.Basic, 3, 2) { }

public sealed class FrenziedClawTrainer() : ClawCommand(CardRarity.Rare, 1, 3)
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips =>
        MegaCrit.Sts2.Core.HoverTips.HoverTipFactory.FromCardWithCardHoverTips<AmbushTrainer>();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [..base.CanonicalVars, new DynamicVar("Bonus", 1)];

    internal void SyncDamage() => DynamicVars.Damage.BaseValue =
        NativeDamage + InstinctEngine.ClawsUsed(Owner) * DynamicVars["Bonus"].BaseValue;

    public override Task AfterCardEnteredCombat(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        if (card == this) SyncDamage();
        return Task.CompletedTask;
    }
}

public abstract class ClawCommand(CardRarity rarity, int damage, int hits)
    : TrainerCommandCard(1, CardType.Attack, rarity, TargetType.AnyEnemy)
{
    public override Task BeforeCombatStart()
    {
        PrideCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected int NativeDamage => damage;
    internal int NativeHits => hits + (IsUpgraded ? 1 : 0);
    protected override string FallbackPortraitPath => ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/unleash.tres");
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CommandDamageVar(damage), TrainerCompat.Hits(hits)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target || !CanStrike(target)) return;
        if (this is FrenziedClawTrainer frenzy) frenzy.SyncDamage();
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitCount(DynamicVars["Hits"].IntValue)
            .WithHitFx("vfx/vfx_attack_slash")
            .Attach().Execute(choiceContext);
        InstinctEngine.RecordClaw(Owner);

    }

    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext choiceContext, Creature beast, CardPlay execution)
    {
        var combatState = beast.CombatState;
        if (combatState == null || !beast.IsAlive) return false;

        var target = execution.Target;
        if (!CanStrike(target)) return false;

        if (this is FrenziedClawTrainer frenzy) frenzy.SyncDamage();
        await AttackAsBeast(choiceContext, beast, target, DynamicVars["Hits"].IntValue);
        InstinctEngine.RecordClaw(Owner);
        return true;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Hits"].UpgradeValueBy(1);
    }
}
