using MedievalSpire.CardEffects.Trainer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

public sealed class StrangleTrainer() : TrainerCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override Task BeforeCombatStart()
    {
        CrimsonCue.Warm(this);
        return base.BeforeCombatStart();
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move), new DynamicVar("Multiplier", 2)];
    protected override void OnUpgrade() => DynamicVars["Multiplier"].UpgradeValueBy(1);

    // 预览与实际攻击共用同一个伤害修正，不能在 OnPlay 中再乘一次。
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() && target is { IsAlive: true } && target.CurrentHp == target.MaxHp
            ? DynamicVars["Multiplier"].BaseValue : 1m;

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).WithHitVfxNode(CrimsonCue.OnHit(this)).Execute(ctx);
    }
}

public sealed class InspireTrainer() : TrainerCommandCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, HoverTipFactory.FromPower<StrengthPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(1)];
    protected override void OnUpgrade() { }
    internal bool Includes(Creature actor, Creature beast) => IsUpgraded || actor != beast;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => await Boost(ctx, Owner.Creature);
    public override Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution) => Boost(ctx, beast);
    private async Task<bool> Boost(PlayerChoiceContext ctx, Creature actor)
    {
        if (!actor.IsAlive) return false;
        foreach (var beast in BeastCommands.GetBeasts(Owner))
            if (beast.IsAlive && Includes(actor, beast))
                await PowerCmd.Apply<StrengthPower>(ctx, beast, DynamicVars.Strength.BaseValue, actor, this);
        return true;
    }
}

public sealed class BattleFuryTrainer() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.SingleplayerOnly;
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
    internal static int CountWounded(Player player, IEnumerable<Creature> units) =>
        units.Count(c => c.IsAlive && c.CurrentHp < c.MaxHp &&
            (c.Side == CombatSide.Enemy || c == player.Creature || c.PetOwner == player));
    private int DrawCount => IsMutable && CombatState is { } combat ? CountWounded(Owner, combat.Creatures) : 0;
    protected override void AddExtraArgsToDescription(LocString description) => description.Add("Wounded", DrawCount);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        int count = DrawCount;
        if (count > 0) await CardPileCmd.Draw(ctx, count, Owner);
    }
}

public sealed class FollowUpTrainer() : TrainerCard(3, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, EnergyHoverTip];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11, ValueProp.Move), new EnergyVar(1)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = card == this ? Math.Max(0, originalCost - InstinctEngine.ActionsThisTurn(Owner)) : originalCost;
        return modifiedCost != originalCost;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState).Execute(ctx);
    }
}

public sealed class RoarTrainer() : TrainerCommandCard(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override Task BeforeCombatStart()
    {
        PrideCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CommandDamageVar(10)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
    private Task Rally(PlayerChoiceContext ctx, Creature actor) =>
        InstinctEngine.Grant(ctx, Owner, c => c == actor ? 0 : 1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState == null) return;
        var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState);
        if (Owner.Character is Trainer trainer)
            attack.WithAttackerAnim(Trainer.RoarTrigger, trainer.AttackAnimDelay);
        await attack.Attach().Execute(ctx);
        await Rally(ctx, Owner.Creature);
    }
    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution)
    {
        if (!beast.IsAlive || beast.CombatState == null) return false;
        await AttackAsBeast(ctx, beast, null);
        await Rally(ctx, beast);
        return true;
    }
}

public sealed class ScavengeTrainer() : TrainerCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<ScavengeTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
}
