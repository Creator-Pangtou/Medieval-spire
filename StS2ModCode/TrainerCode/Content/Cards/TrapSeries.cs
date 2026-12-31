using MedievalSpire.CardEffects.Trainer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Powers;
using TrainerMod.Keywords;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

public sealed class HarvestTrainer() : TrainerCard(5, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger), EnergyHoverTip];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move), new EnergyVar(1)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = card == this ? Math.Max(0, originalCost - InstinctEngine.TriggerCount(Owner)) : originalCost;
        return modifiedCost != originalCost;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
}

public sealed class PatienceTrainer() : TrainerCard(2, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(11, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(ctx, Owner.Creature, 2, Owner.Creature, this);
    }
}

public abstract class TriggerGuard(int cost, CardRarity rarity, int block, int extra)
    : TriggerCard(cost, CardType.Skill, rarity, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerBlockVar(block)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(extra);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
}

// 在离开手牌前保存相邻关系，等出牌成功才触发。交付指令不经过 AfterCardPlayed。
[HarmonyPatch(typeof(CardPile), nameof(CardPile.RemoveInternal))]
internal static class HandNeighbors
{
    private sealed record Pair(CardModel? Left, CardModel? Right);
    private static readonly ConditionalWeakTable<CardModel,Pair> Neighbors = new();

    private static void Prefix(CardPile __instance, CardModel card)
    {
        if (__instance.Type == PileType.Play) return;
        Neighbors.Remove(card);
        if (__instance.Type != PileType.Hand) return;
        Remember(__instance.Cards, card);
    }

    internal static void Remember(IReadOnlyList<CardModel> hand, CardModel card)
    {
        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] != card) continue;
            var left = i > 0 ? hand[i-1] : null;
            var right = i+1 < hand.Count ? hand[i+1] : null;
            if (left is TailwindTrainer || right is TailwindTrainer)
                Neighbors.AddOrUpdate(card, new Pair(left, right));
            return;
        }
    }
    internal static bool Adjacent(CardModel played, CardModel other) =>
        Neighbors.TryGetValue(played, out var pair) && (other == pair.Left || other == pair.Right);
}

public sealed class TailwindTrainer() : TriggerGuard(2, CardRarity.Common, 6, 3)
{
    public override Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play) =>
        play.Player == Owner && play.IsFirstInSeries && HandNeighbors.Adjacent(play.Card, this)
            ? TriggerAsync(ctx) : Task.CompletedTask;
}

public sealed class QuicksandTrainer() : IntentTrap(2, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Weak", 1)];
    protected override void OnUpgrade() => DynamicVars["Weak"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<WeakPower>()];
    protected override IEnumerable<CardKeyword> OtherKeywords => [CardKeyword.Exhaust];
    internal override bool Matches(MonsterModel monster) => monster.IntendsToAttack;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is { IsAlive:true } target)
        {
            TrapCue.Spring(this, target);
                await PowerCmd.Apply<WeakPower>(ctx, target, DynamicVars["Weak"].IntValue, Owner.Creature, this);
        }
    }
}

public sealed class PreparedTrainer() : TriggerGuard(3, CardRarity.Common, 8, 2)
{
    public override Task BeforeCombatStartLate() => TriggerAsync(new BlockingPlayerChoiceContext());
}

public sealed class MusterTrainer() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip, TrainerHoverTips.Command];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move), new EnergyVar(2)];
    protected override void OnUpgrade() => DynamicVars["Energy"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<EnergyNextTurnPower>(ctx, Owner.Creature, DynamicVars["Energy"].BaseValue, Owner.Creature, this);
        if (Owner.Creature.GetPower<MusterTrainerPower>() == null)
            await PowerCmd.Apply<MusterTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
    }
}

public sealed class InspectTrainer() : TriggerCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Cards", 1)];
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1);

    // The normal turn-start hook runs after the player's opening draw.
    public override Task AfterPlayerTurnStart(PlayerChoiceContext ctx, Player player) =>
        player == Owner && player.PlayerCombatState?.TurnNumber % 2 == 1 ? TriggerAsync(ctx) : Task.CompletedTask;

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (Owner.PlayerCombatState?.Hand.Cards.Count is not > 0) return;
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, DynamicVars["Cards"].IntValue);
        var selected = (await CardSelectCmd.FromHandForDiscard(ctx, Owner, prefs, null, this)).ToList();
        if (selected.Count > 0) await CardCmd.DiscardAndDraw(ctx, selected, selected.Count);
    }
}

public sealed class NatureTrainer() : TrainerCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<NatureTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
}

public sealed class SetTrapsTrainer() : TrainerCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<SetTrapsTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
}

public sealed class VolleyTrainer() : TrainerCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override Task BeforeCombatStart()
    {
        ArsenalCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(4), new ExtraDamageVar(2),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) => InstinctEngine.TriggerCount(card.Owner))
    ];
    protected override void OnUpgrade() => DynamicVars.ExtraDamage.UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } target) return;
        var damage = (CalculatedDamageVar)DynamicVars["CalculatedDamage"];
        await DamageCmd.Attack(damage.Calculate(target)).FromCard(this, play).Targeting(target).WithArsenal(target).Execute(ctx);
    }
}

public sealed class LandMineTrainer() : TriggerCard(3, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    protected override IEnumerable<CardKeyword> OtherKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerDamageVar(8)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);

    internal bool EnteredDiscard(CardModel card, PileType oldPileType) =>
        card == this && oldPileType != PileType.Discard && Pile?.Type == PileType.Discard;

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy) =>
        EnteredDiscard(card, oldPileType)
            ? TriggerAsync(new BlockingPlayerChoiceContext()) : Task.CompletedTask;

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState).Execute(ctx);
        await CardPileCmd.Draw(ctx, 1, Owner);
    }
}

public sealed class LightFuseTrainer() : TrainerCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);

    internal static TriggerCard[] Targets(CardPile discard) => discard.Cards.OfType<TriggerCard>()
        .Where(c => c.Keywords.Contains(TrainerKeywords.Trigger)).ToArray();

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (Owner.PlayerCombatState?.DiscardPile is not { } discard) return;
        foreach (var card in Targets(discard))
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) break;
            if (card.Pile == discard) await card.TriggerAsync(ctx);
        }
    }
}

public sealed class FeastTrainer() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState == null) return;
        foreach (var unit in CombatState.Creatures.Where(c => c.IsAlive).ToArray())
            await CreatureCmd.GainBlock(unit, DynamicVars.Block, play);
    }
}

public sealed class BoulderTrapTrainer() : TriggerCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerDamageVar(5), new PowerVar<StrengthPower>(1)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
    private bool initialEntry;
    public override async Task BeforeCombatStart()
    {
        TrapCue.Warm(this);
        if (!initialEntry && Pile?.Type == PileType.Draw)
            await Weaken(new BlockingPlayerChoiceContext());
    }
    public override Task BeforeCombatStartLate() => TriggerAsync(new BlockingPlayerChoiceContext());
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy) =>
        card == this && Pile?.Type == PileType.Draw && oldPileType != PileType.Draw && CombatManager.Instance.IsInProgress
            ? Weaken(new BlockingPlayerChoiceContext()) : Task.CompletedTask;

    private async Task Weaken(PlayerChoiceContext ctx)
    {
        initialEntry = true;
        if (CombatState == null) return;
        var enemies = CombatState.HittableEnemies.Where(c => c.IsAlive).ToList();
        if (enemies.Count > 0 && Owner.RunState.Rng.CombatTargets.NextItem(enemies) is { } enemy)
            await PowerCmd.Apply<StrengthPower>(ctx, enemy, -DynamicVars.Strength.BaseValue, Owner.Creature, this);
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
                .WithNoAttackerAnim()
                .TargetingRandomOpponents(CombatState)
                .WithHitVfxNode(TrapCue.OnHit(this)).Execute(ctx);
    }
}

public sealed class RelentlessTrainer() : TriggerGuard(2, CardRarity.Rare, 2, 1)
{
    private bool checkingHand;
    private CardModel? drawnCard;

    public override async Task AfterHandEmptied(PlayerChoiceContext ctx, Player player)
    {
        if (player != Owner || checkingHand || player.PlayerCombatState is not { } state ||
            state.Hand.Cards.Count != 0) return;

        // 侧翼可能在 Draw 返回前就自动打出。等本次触发彻底结算再响应新一轮空手。
        checkingHand = true;
        try
        {
            HashSet<CardModel>? seen = null;
            do
            {
                drawnCard = null;
                await TriggerAsync(ctx);
                if (drawnCard == null || state.Hand.Cards.Count != 0 || player.PlayerCombatState != state) break;
                // 同一轮只追踪不同的实牌，避免反复洗回同一张侧翼形成无限循环。
                seen ??= new(ReferenceEqualityComparer.Instance);
                if (!seen.Add(drawnCard)) break;
            } while (state.DrawPile.Cards.Concat(state.DiscardPile.Cards)
                .Any(c => c != this && !seen.Contains(c)));
        }
        finally
        {
            drawnCard = null;
            checkingHand = false;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await base.OnPlay(ctx, play);
        var drawn = await CardPileCmd.Draw(ctx, 1, Owner);
        if (checkingHand) drawnCard = drawn.FirstOrDefault();
    }
}

public sealed class CullTrainer() : TrainerCard(10, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(16, ValueProp.Move), new EnergyVar(1)];
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4);
    }
    // Clones carry both the combat cost modifiers and the number already applied.
    private int discountedLosses;
    internal void SyncCost(ICombatState combat)
    {
        int total = CullLossHistory.Count(combat);
        if (total <= discountedLosses) return;
        EnergyCost.AddThisCombat(discountedLosses - total);
        discountedLosses = total;
        InvokeEnergyCostChanged();
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (delta < 0 && CombatState is { } combat) SyncCost(combat);
        return Task.CompletedTask;
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card == this && CombatState is { } combat) SyncCost(combat);
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState).Execute(ctx);
    }
}

public sealed class TrapMasterTrainer() : TrainerCard(0, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger), EnergyHoverTip];
    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        int discount = ResolveEnergyXValue();
        if (discount > 0)
            await PowerCmd.Apply<TrapMasterTrainerPower>(ctx, Owner.Creature, discount, Owner.Creature, this);
    }
}

public sealed class BloodSiphonTrainer() : TrainerCard(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override Task BeforeCombatStart()
    {
        CrimsonCue.Warm(this);
        return base.BeforeCombatStart();
    }

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8, ValueProp.Move),
        new CalculationBaseVar(0),
        new CalculationExtraVar(1),
        new CalculatedBlockVar(ValueProp.Move).WithMultiplier(static (card, target) =>
            target == null ? 0 : MissingHp(target, card.DynamicVars.Damage.PreviewValue))
    ];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);

    // Only the targeting preview projects incoming damage. Resolution reads the actual HP after the hit.
    internal static int MissingHp(Creature target, decimal projectedDamage = 0)
    {
        int projectedLoss = Math.Max(0, (int)projectedDamage - target.Block);
        return Math.Clamp(target.MaxHp - target.CurrentHp + projectedLoss, 0, target.MaxHp);
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } target) return;
        var cue = new CrimsonCue.Siphon(this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target)
            .WithHitVfxNode(cue.Impact).Execute(ctx);
        if (Owner.Creature.IsAlive)
        {
            int amount = MissingHp(target);
            if (amount > 0) cue.ReturnFlow();
            await CreatureCmd.GainBlock(Owner.Creature, amount, DynamicVars.CalculatedBlock.Props, play);
        }
    }
}
