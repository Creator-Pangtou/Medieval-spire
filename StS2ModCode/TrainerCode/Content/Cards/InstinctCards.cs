using MedievalSpire.CardEffects.Trainer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using MegaCrit.Sts2.Core.HoverTips;

namespace TrainerMod.Content.Cards;

public abstract class TrainerStrike(int cost,int damage, int upgrade) : TrainerCard(cost,CardType.Attack,CardRarity.Common,TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(damage,ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(upgrade);
    protected async Task Hit(PlayerChoiceContext ctx, CardPlay play, int hits=1)
    {
        if (play.Target is { } target)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this,play).Targeting(target).WithHitCount(hits).WithArsenal(target).Execute(ctx);
    }
}

public sealed class AssaultTrainer() : TrainerStrike(1,4,1)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [.. base.CanonicalVars, TrainerCompat.Hits(2), new DynamicVar("Cards", 1)];
    protected override void OnUpgrade()
    {
        base.OnUpgrade();
        DynamicVars["Cards"].UpgradeValueBy(1);
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await Hit(ctx,play,DynamicVars["Hits"].IntValue);
        await CardPileCmd.Draw(ctx,DynamicVars["Cards"].IntValue,Owner);
    }
}

public sealed class MercilessLash() : TrainerStrike(2,14,4)
{
    public override Task BeforeCombatStart()
    {
        ArsenalCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [.. base.CanonicalVars, new DynamicVar("Instinct", 1)];
    protected override void OnUpgrade()
    {
        base.OnUpgrade();
        DynamicVars["Instinct"].UpgradeValueBy(1);
    }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts,TrainerHoverTips.Instinct];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await Hit(ctx,play);
        await InstinctEngine.Random(ctx,Owner,DynamicVars["Instinct"].IntValue);
    }
}

public sealed class TripwireHook() : TrainerStrike(1,8,3)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger)];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await Hit(ctx,play);
        if (Owner.PlayerCombatState == null || CombatManager.Instance.IsOverOrEnding) return;
        var options = Owner.PlayerCombatState.DrawPile.Cards.OfType<TriggerCard>()
            .Where(c => c.Keywords.Contains(TrainerMod.Keywords.TrainerKeywords.Trigger)).ToList();
        if (options.Count > 0 && Owner.RunState.Rng.CombatCardGeneration.NextItem(options) is { } chosen)
            await chosen.TriggerAsync(ctx);
    }
}

public sealed class HasteTrainer() : TriggerCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self)
{
    private int round, count;
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
    public override Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Player != Owner || play.Card.Type != CardType.Attack || CombatState == null) return Task.CompletedTask;
        if (round != CombatState.RoundNumber) { round = CombatState.RoundNumber; count = 0; }
        return ++count % 3 == 0 ? TriggerAsync(ctx) : Task.CompletedTask;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => await CardPileCmd.Draw(ctx,1,Owner);
}

public sealed class RushTrainer() : TrainerCommandCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Cards", 2)];
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts,TrainerHoverTips.Instinct];
    private async Task Resolve(PlayerChoiceContext ctx)
    {
        await InstinctEngine.Random(ctx, Owner, 1);
        await CardPileCmd.Draw(ctx,DynamicVars["Cards"].IntValue,Owner);
    }
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => Resolve(ctx);
    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution)
    {
        await Resolve(ctx);
        return true;
    }
}

public sealed class ExcitementTrainer() : TriggerCard(2,CardType.Skill,CardRarity.Rare,TargetType.Self)
{
    private int actions;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Command, HoverTipFactory.FromPower<StrengthPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Executions", 4)];
    protected override void OnUpgrade() => DynamicVars["Executions"].UpgradeValueBy(-1);
    internal Task CountAction(PlayerChoiceContext ctx)
    {
        if (++actions < DynamicVars["Executions"].IntValue) return Task.CompletedTask;
        actions = 0;
        return TriggerAsync(ctx);
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        foreach(var c in BeastCommands.GetBeasts(Owner))
            await PowerCmd.Apply<StrengthPower>(ctx,c,1,Owner.Creature,this);
    }
}

public abstract class ChooseBeast(int cost, CardType type, CardRarity rarity) : TrainerCard(cost,type,rarity,TargetType.AnyAlly)
{
    public sealed override bool CanTargetOwnBeast => true;
    public bool Valid(Creature? c) => BeastCommands.IsOwnedBeast(c,Owner);
}

public sealed class SurvivalTrainer() : ChooseBeast(0,CardType.Skill,CardRarity.Uncommon)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Bonus", 2)];
    protected override void OnUpgrade() => DynamicVars["Bonus"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts,TrainerHoverTips.Instinct,HoverTipFactory.FromPower<StrengthPower>()];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } victim || !Valid(victim)) return;
        await TrainerCompat.Sacrifice(victim,this);
        if (victim.IsAlive || Owner.Creature.IsDead) return;
        int bonus=DynamicVars["Bonus"].IntValue;
        foreach (var c in BeastCommands.GetBeasts(Owner))
            await PowerCmd.Apply<StrengthPower>(ctx,c,bonus,Owner.Creature,this);
        await InstinctEngine.Grant(ctx,Owner,_=>bonus);
    }
}

public sealed class ReadyTrainer() : TriggerCard(0,CardType.Skill,CardRarity.Uncommon,TargetType.Self)
{
    public override bool GainsBlock => true;
    private int round, count;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerBlockVar(3), new DynamicVar("Plays", 4)];
    protected override void OnUpgrade() => DynamicVars["Plays"].UpgradeValueBy(-1);
    public override Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Player != Owner || CombatState == null) return Task.CompletedTask;
        if (round != CombatState.RoundNumber) { round = CombatState.RoundNumber; count = 0; }
        return ++count == DynamicVars["Plays"].IntValue ? TriggerAsync(ctx) : Task.CompletedTask;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => await CreatureCmd.GainBlock(Owner.Creature,DynamicVars.Block,play);
}

public sealed class SharpenTrainer() : TrainerCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<AmbushTrainer>(IsUpgraded);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        for (int i=0; i<2 && CombatState != null; i++)
        {
            var claw=CombatState.CreateCard<AmbushTrainer>(Owner);
            if(IsUpgraded) CardCmd.Upgrade(claw);
            claw.MakeFreeOnceThisTurn();
            await CardPileCmd.AddGeneratedCardToCombat(claw,PileType.Hand,Owner);
        }
    }
}

public sealed class StoneToss() : TrainerCard(1,CardType.Power,CardRarity.Uncommon,TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 4)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(2);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<StoneTossPower>(ctx,Owner.Creature,DynamicVars["Amount"].IntValue,Owner.Creature,this);
}

public sealed class FeedBeasts() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Beasts, HoverTipFactory.FromPower<StrengthPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(3)];
    protected override void OnUpgrade() => DynamicVars.Strength.UpgradeValueBy(2);

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        for (int i = 0; i < DynamicVars.Strength.IntValue; i++)
        {
            var beasts = BeastCommands.GetBeasts(Owner);
            if (beasts.Count == 0) break;
            if (Owner.RunState.Rng.CombatTargets.NextItem(beasts) is not { } target) break;
            await PowerCmd.Apply<StrengthPower>(ctx, target, 1, Owner.Creature, this);
        }
    }
}

public sealed class TakeCoverTrainer() : TrainerCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Command];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<TakeCoverTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
    }
}

public sealed class SpecialTraining() : ChooseBeast(2,CardType.Power,CardRarity.Rare)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Instinct, TrainerHoverTips.Beasts, TrainerHoverTips.Command];
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (!Valid(play.Target) || BeastCommands.GetCommandPower(play.Target) is not { } slot) return;
        slot.Threshold = 2;
        TrainerMod.UI.CommandSlotBar.UpdateMeter(play.Target!);
        await InstinctEngine.Grant(ctx,Owner,_=>0);
    }
}

public sealed class ReflexTrainer() : TrainerCard(1,CardType.Power,CardRarity.Rare,TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts,TrainerHoverTips.Instinct,HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger)];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 1)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<ReflexTrainerPower>(ctx, Owner.Creature, DynamicVars["Amount"].BaseValue, Owner.Creature, this);
}

public sealed class PrimalForm() : TrainerCard(3,CardType.Power,CardRarity.Rare,TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Instinct", 4)];
    protected override void OnUpgrade() => DynamicVars["Instinct"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts,TrainerHoverTips.Command,TrainerHoverTips.Instinct];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        bool first=BeastCommands.GetCommandPower(Owner.Creature)==null;
        var form=await PowerCmd.Apply<PrimalFormPower>(ctx,Owner.Creature,DynamicVars["Instinct"].IntValue,Owner.Creature,this);
        if (first && form!=null) await InstinctEngine.InitialCommand(ctx,Owner,form);
    }
}
