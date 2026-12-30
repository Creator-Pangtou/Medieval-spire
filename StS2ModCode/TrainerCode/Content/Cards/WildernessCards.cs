using MedievalSpire.CardEffects.Trainer;
using System.Collections.Generic;
using System.Threading.Tasks;
using TrainerMod.Content.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

public sealed class PetTrainer() : ChooseBeast(1, CardType.Skill, CardRarity.Common)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct, TrainerHoverTips.Command];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Instinct", 1)];
    protected override void OnUpgrade() => DynamicVars["Instinct"].UpgradeValueBy(1);
    internal int Points(bool empty) => DynamicVars["Instinct"].IntValue + (empty ? 2 : 0);
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } beast || !Valid(beast) || BeastCommands.GetCommandPower(beast) is not { } power)
            return Task.CompletedTask;
        int amount = Points(power.Peek(0) == null);
        return InstinctEngine.Grant(ctx, Owner, c => c == beast ? amount : 0);
    }
}

public sealed class ForestDealTrainer() : TriggerCard(3, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar(20)];
    protected override void OnUpgrade() => DynamicVars.Gold.UpgradeValueBy(5);
    internal static bool Eligible(int hp) => hp is > 0 and <= 40;
    private Task CheckHealth() => Eligible(Owner.Creature.CurrentHp)
        ? TriggerAsync(new BlockingPlayerChoiceContext()) : Task.CompletedTask;
    public override Task BeforeCombatStartLate() => CheckHealth();
    public override Task AfterCurrentHpChanged(Creature creature, decimal delta) =>
        creature == Owner.Creature ? CheckHealth() : Task.CompletedTask;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<ForestDealTrainerPower>(ctx, Owner.Creature, DynamicVars.Gold.BaseValue, Owner.Creature, this);
}

public sealed class EffortlessTrainer() : TrainerCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<EffortlessTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
}

public sealed class PassiveIncomeTrainer() : TrainerCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger), EnergyHoverTip];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<PassiveIncomeTrainerPower>(ctx, Owner.Creature, DynamicVars["Energy"].BaseValue, Owner.Creature, this);
}

public sealed class WildCallTrainer() : TrainerCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5, ValueProp.Move), new DynamicVar("HpLoss", 2)];
    protected override void OnUpgrade() => DynamicVars["HpLoss"].UpgradeValueBy(-1);
    public override Task BeforeCombatStart()
    {
        WildernessSpirits.Warm(true);
        return base.BeforeCombatStart();
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await LegionEffects.Lose(ctx, Owner.Creature, DynamicVars["HpLoss"].IntValue, this);
        if (Owner.Creature.IsDead) return;
        WildernessSpirits.Play(Owner.Creature);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await CardPileCmd.Draw(ctx, 2, Owner);
    }
}

public sealed class MinefieldTrainer() : TrainerCard(2, CardType.Skill, CardRarity.Rare, TargetType.AnyAlly)
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Mines", 4)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<LandMineTrainer>(IsUpgraded);
    // The upgrade changes only the generated cards via IsUpgraded.
    protected override void OnUpgrade() { }
    internal bool CanSelect(Creature? target) =>
        target is { IsAlive: true, Player: { } ally } && ally != Owner && target.Side == Owner.Creature.Side;
    internal static async Task GiveMines(Player recipient, Player creator, int count, bool upgraded)
    {
        if (recipient.Creature.CombatState is not { } battle) return;
        // The native hand pile redirects overflow into discard, triggering each mine.
        for (int i = 0; i < count && recipient.Creature.IsAlive; i++)
        {
            var mine = battle.CreateCard<LandMineTrainer>(recipient);
            if (upgraded) CardCmd.Upgrade(mine);
            await CardPileCmd.AddGeneratedCardToCombat(mine, PileType.Hand, creator);
        }
    }
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (!CanSelect(play.Target) || play.Target?.Player is not { } ally) return Task.CompletedTask;
        return GiveMines(ally, Owner, DynamicVars["Mines"].IntValue, IsUpgraded);
    }
}

public sealed class ReconTrainer() : TrainerCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move), new DynamicVar("Cards", 2)];
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2);
        DynamicVars["Cards"].UpgradeValueBy(1);
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } target) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(ctx);
        for (int i = 0; i < DynamicVars["Cards"].IntValue; i++)
        {
            if (LegionEffects.RandomCommand(Owner) is not { } command) break;
            await CardPileCmd.AddGeneratedCardToCombat(command, PileType.Hand, Owner);
        }
    }
}

public sealed class FlashTrapTrainer() : TrainerCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger)];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 6)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(2);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<FlashTrapTrainerPower>(ctx, Owner.Creature, DynamicVars["Amount"].BaseValue, Owner.Creature, this);
}
