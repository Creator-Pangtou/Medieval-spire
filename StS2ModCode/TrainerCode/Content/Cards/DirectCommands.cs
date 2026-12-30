using MedievalSpire.CardEffects.Trainer;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Powers;
using TrainerMod.Keywords;

namespace TrainerMod.Content.Cards;

public abstract class SingleHitCommand(int cost, int damage, int upgrade)
    : TrainerCommandCard(cost, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CommandDamageVar(damage)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(upgrade);

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is { } target) await Strike(ctx, Owner.Creature, target, play);
    }

    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution)
    {
        if (!beast.IsAlive || execution.Target is not { } target) return false;
        await Strike(ctx, beast, target, null);
        return true;
    }

    private async Task Strike(PlayerChoiceContext ctx, Creature actor, Creature target, CardPlay? play)
    {
        if (!CanStrike(target)) return;
        await BeforeHit(ctx, actor);
        if (!actor.IsAlive || !target.IsAlive) return;
        if (play != null)
        {
            var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target);
            if (this is RendTrainer) attack.WithHitVfxNode(CrimsonCue.OnHit(this));
            await attack.Execute(ctx);
        }
        else
            await AttackAsBeast(ctx, actor, target);
        if (CanStrike(target)) await AfterHit(ctx, actor, target);
    }

    protected virtual Task BeforeHit(PlayerChoiceContext ctx, Creature actor) => Task.CompletedTask;
    protected virtual Task AfterHit(PlayerChoiceContext ctx, Creature actor, Creature target) => Task.CompletedTask;
}

public sealed class RendTrainer() : SingleHitCommand(1, 5, 3)
{
    public override Task BeforeCombatStart()
    {
        CrimsonCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VulnerablePower>()];
    protected override async Task AfterHit(PlayerChoiceContext ctx, Creature actor, Creature target) =>
        await PowerCmd.Apply<VulnerablePower>(ctx, target, 1, actor, this);
}

public sealed class RecklessChargeTrainer() : SingleHitCommand(2, 11, 4)
{
    protected override Task BeforeHit(PlayerChoiceContext ctx, Creature actor) =>
        LegionEffects.Lose(ctx, actor, 3, this);
}

public sealed class ToughHideTrainer() : TrainerCommandCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CommandBlockVar(10), new BeastBlockBonusVar(10)];
    protected override void OnUpgrade() => DynamicVars["Bonus"].UpgradeValueBy(5);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);

    internal decimal BeastBlock => DynamicVars.Block.BaseValue + DynamicVars["Bonus"].BaseValue;
    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution)
    {
        if (!beast.IsAlive) return false;
        await CreatureCmd.GainBlock(beast, CommandBlockVar.Enchanted(this, BeastBlock), ValueProp.Move, null, fast: true);
        return true;
    }
}

public sealed class HandsOnTrainer() : TrainerCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Command, HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 2)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<HandsOnTrainerPower>(ctx, Owner.Creature, DynamicVars["Amount"].BaseValue, Owner.Creature, this);
}
