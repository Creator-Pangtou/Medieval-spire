using MedievalSpire.CardEffects.Trainer;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

public sealed class SalvageTrainer() : TrainerCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3, ValueProp.Move)];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (PileType.Discard.GetPile(Owner).Cards.Count == 0) return;
        var selected = await CardSelectCmd.FromCombatPile(ctx, PileType.Discard.GetPile(Owner), Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1));
        if (selected.FirstOrDefault() is { } card)
            await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
    }
}

internal static class FormationTargets
{
    internal static IEnumerable<Creature> Living(Player owner) => BeastCommands.GetBeasts(owner)
        .Where(c => c != owner.Creature)
        .OrderBy(c => BeastCommands.GetCommandPower(c)?.Rank);
}

public sealed class HeavyWhipTrainer() : TrainerCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override Task BeforeCombatStart()
    {
        ArsenalCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14, ValueProp.Move), new DynamicVar("HpLoss", 3)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target == null) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).WithArsenal(play.Target).Execute(ctx);
        if (FormationTargets.Living(Owner).FirstOrDefault() is { } beast)
            await LegionEffects.Lose(ctx, beast, DynamicVars["HpLoss"].IntValue, this);
    }
}

public sealed class LeadPackTrainer() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await InstinctEngine.Grant(ctx, Owner, _ => 1);
    }
}

public sealed class FlankTrainer() : TriggerCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override void OnUpgrade() => DynamicVars["Energy"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PlayerCmd.GainEnergy(DynamicVars["Energy"].BaseValue, Owner);

    internal bool AtEdge(IReadOnlyList<CardModel> hand) => hand.Count > 0 && (hand[0] == this || hand[^1] == this);
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner || (oldPileType != PileType.Hand && card.Pile?.Type != PileType.Hand)
            || Pile is not { Type: PileType.Hand } hand || FlankDrawPatch.Defer(Owner, hand))
            return Task.CompletedTask;
        return CheckEdge();
    }

    internal Task CheckEdge() => Pile is { Type: PileType.Hand } hand && AtEdge(hand.Cards)
        ? TriggerAsync(new BlockingPlayerChoiceContext()) : Task.CompletedTask;
}

public sealed class TimedDynamiteTrainer() : TriggerCard(99, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    private const int Interval = 20;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerDamageVar(40), new DynamicVar("Remaining", Interval)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(10);
    public override Task OnEnqueuePlayVfx(Creature? target)
    {
        DynamiteCue.Arm(this);
        return base.OnEnqueuePlayVfx(target);
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState != null)
            await DynamiteCue.Configure(DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState), this).Execute(ctx);
    }

    public override async Task BeforeCombatStart()
    {
        DynamiteCue.Warm();
        if (Pile?.Type == PileType.Draw) await CardPileCmd.Add(this, PileType.Discard);
    }

    public override void ModifyShuffleOrder(Player player, List<CardModel> cards, bool isInitialShuffle)
    {
        if (!isInitialShuffle && player == Owner && Pile?.Type == PileType.Discard) cards.Remove(this);
    }

    internal int Spend(int amount)
    {
        var remaining = DynamicVars["Remaining"];
        int spent = Interval - remaining.IntValue + amount;
        remaining.BaseValue = Interval - spent % Interval;
        return spent / Interval;
    }

    public override async Task AfterEnergySpent(CardModel card, int amount)
    {
        if (card.Owner != Owner || amount <= 0 || Pile?.Type == PileType.Exhaust) return;
        int times = Spend(amount);
        for (int i = 0; i < times; i++) await TriggerAsync(new BlockingPlayerChoiceContext());
    }
}

public sealed class PlantMineTrainer() : TrainerCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9, ValueProp.Move)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [.. HoverTipFactory.FromCardWithCardHoverTips<LandMineTrainer>(IsUpgraded), HoverTipFactory.FromKeyword(CardKeyword.Retain)];

    internal void PrepareMine(LandMineTrainer mine)
    {
        if (IsUpgraded) CardCmd.Upgrade(mine);
        mine.GiveSingleTurnRetain();
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } target) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(ctx);
        if (CombatState is not { } battle || Owner.Creature.IsDead) return;
        var mine = battle.CreateCard<LandMineTrainer>(Owner);
        PrepareMine(mine);
        await CardPileCmd.AddGeneratedCardToCombat(mine, PileType.Hand, Owner);
    }
}

public sealed class CookThroughTrainer() : TrainerCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11, ValueProp.Move), new HealVar(3)];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3);
        DynamicVars.Heal.UpgradeValueBy(1);
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } target) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(ctx);
        if (FormationTargets.Living(Owner).FirstOrDefault() is { } beast)
            await CreatureCmd.Heal(beast, DynamicVars.Heal.BaseValue);
    }
}
