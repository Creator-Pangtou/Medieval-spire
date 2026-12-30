using MedievalSpire.CardEffects.Trainer;
using MegaCrit.Sts2.Core.HoverTips;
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
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using System.Runtime.CompilerServices;

namespace TrainerMod.Content.Cards;

public abstract class IntentTrap(int cost, CardRarity rarity, TargetType target)
    : TriggerCard(cost, CardType.Skill, rarity, target)
{
    public override Task BeforeCombatStart()
    {
        TrapCue.Warm(this);
        return base.BeforeCombatStart();
    }

    internal virtual bool Matches(MonsterModel monster) => !monster.IntendsToAttack;
    internal Task React(PlayerChoiceContext context, Creature enemy) =>
        TriggerAsync(context, TargetType == TargetType.AnyEnemy ? enemy : null);

    protected async Task ApplyTrapDebuff<T>(PlayerChoiceContext ctx, Creature enemy, int amount) where T : PowerModel
    {
        // 敌方回合首次施加该减益时，保留到下个玩家回合。已有层数仍应正常消耗一层。
        bool deferTick = enemy.CombatState?.CurrentSide == CombatSide.Enemy
            && enemy.GetPower<T>() == null;
        var power = await PowerCmd.Apply<T>(ctx, enemy, amount, Owner.Creature, this);
        if (deferTick && power is { Amount: > 0 } && enemy.GetPower<T>() == power)
            power.SkipNextDurationTick = true;
    }
}

public sealed class SnareTrap() : IntentTrap(1, CardRarity.Basic, TargetType.AnyEnemy)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VulnerablePower>()];

    public override TargetType TargetType => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState == null) return;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
            if (IsUpgraded || enemy == play.Target)
                {
                    TrapCue.Spring(this, enemy);
                    await ApplyTrapDebuff<VulnerablePower>(ctx, enemy, 1);
                }
    }
}

public sealed class DeathTrap() : IntentTrap(1, CardRarity.Ancient, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 1)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VulnerablePower>(), HoverTipFactory.FromPower<WeakPower>()];

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState == null) return;
        int amount = DynamicVars["Amount"].IntValue;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            TrapCue.Spring(this, enemy);
            await ApplyTrapDebuff<VulnerablePower>(ctx, enemy, amount);
            await ApplyTrapDebuff<WeakPower>(ctx, enemy, amount);
            await LegionEffects.Lose(ctx, enemy, enemy.CurrentHp / 10, this);
        }
    }
}

// 让牙齿识别初始陷阱，魔典会自动排除这张专属升级牌。
[HarmonyPatch(typeof(ArchaicTooth), "get_TranscendenceUpgrades")]
internal static class TrapUpgradePatch
{
    private static void Postfix(Dictionary<ModelId, CardModel> __result) =>
        __result[ModelDb.Card<SnareTrap>().Id] = ModelDb.Card<DeathTrap>();
}

public sealed class IceTrap() : IntentTrap(2, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StrengthLoss", 2)];
    protected override void OnUpgrade() => DynamicVars["StrengthLoss"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    protected override IEnumerable<CardKeyword> OtherKeywords => [CardKeyword.Exhaust];
    internal override bool Matches(MonsterModel monster) =>
        monster.NextMove.Intents.OfType<AttackIntent>().Any(i => i.Repeats > 1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState == null) return;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
            {
                TrapCue.Spring(this, enemy);
                await PowerCmd.Apply<IceTrapStrengthPower>(ctx, enemy, DynamicVars["StrengthLoss"].IntValue, Owner.Creature, this);
            }
    }
}

// ExecuteEnemyTurn normally freezes and hides the numbers before calling PerformMove.
// Defer only that visual step. Trap resolution must also run on clients without a node.
[HarmonyPatch(typeof(NCreature), nameof(NCreature.PerformIntent))]
internal static class TrapIntentDisplay
{
    private static readonly ConditionalWeakTable<MonsterModel, NCreature> Deferred = new();
    [ThreadStatic] private static NCreature? replaying;

    internal static bool NeedsRefresh(MonsterModel monster, IEnumerable<IntentTrap> traps) =>
        traps.Any(t => (t is QuicksandTrainer or IceTrap) && t.Matches(monster));

    private static bool Prefix(NCreature __instance, ref Task __result)
    {
        if (replaying == __instance || __instance.Entity is not
            { IsAlive: true, Side: CombatSide.Enemy, Monster: { SpawnedThisTurn: false } monster, CombatState: { } state }
            || !NeedsRefresh(monster, IntentTrapPatch.Available(state))) return true;
        Deferred.AddOrUpdate(monster, __instance);
        __result = Task.CompletedTask;
        return false;
    }

    internal static NCreature? TakeDeferred(MonsterModel monster)
    {
        if (!Deferred.TryGetValue(monster, out var node)) return null;
        Deferred.Remove(monster);
        return node;
    }

    internal static async Task Finish(MonsterModel monster, NCreature node)
    {
        if (!Godot.GodotObject.IsInstanceValid(node) || !node.IsInsideTree() ||
            node.Entity != monster.Creature || monster.Creature.CombatState is not { } state) return;
        await node.UpdateIntent(state.PlayerCreatures);
        Task display;
        replaying = node;
        try { display = node.PerformIntent(); }
        finally { replaying = null; }
        await display;
    }
}

[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.PerformMove))]
internal static class IntentTrapPatch
{
    internal static IEnumerable<IntentTrap> Available(ICombatState state) =>
        state.Players.SelectMany(p => p.PlayerCombatState?.AllCards ?? []).OfType<IntentTrap>()
            .Where(c => c.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard);

    [ThreadStatic] private static MonsterModel? resuming;
    private static bool Prefix(MonsterModel __instance, ref Task __result)
    {
        if (resuming == __instance || __instance.Creature is not { IsAlive:true, Side:CombatSide.Enemy } enemy
            || enemy.CombatState is not { } state) return true;
        // Consume the pending display before resolving: a chain reaction may kill this enemy.
        var display = TrapIntentDisplay.TakeDeferred(__instance);
        var traps = Available(state).Where(c => c.Matches(__instance)).ToArray();
        if (traps.Length == 0 && display == null) return true;
        __result = Resolve(__instance, traps, display);
        return false;
    }

    private static async Task Resolve(MonsterModel monster, IntentTrap[] traps, NCreature? display)
    {
        var ctx = new BlockingPlayerChoiceContext();
        foreach (var trap in traps)
        {
            if (!monster.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
            await trap.React(ctx, monster.Creature);
        }
        if (!monster.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        if (display != null) await TrapIntentDisplay.Finish(monster, display);
        if (!monster.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        // 仅在同步进入原方法时跳过本前缀，不能跨 await 留下全局标志。
        Task move;
        resuming = monster;
        try { move = monster.PerformMove(); }
        finally { resuming = null; }
        await move;
    }
}

public sealed class BlastTrap() : TriggerCard(2, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    public override Task BeforeCombatStart()
    {
        TrapCue.Warm(this);
        return base.BeforeCombatStart();
    }

    private int hits;
    // 每段攻击对每个原目标只调用一次伤害前钩子。群攻可能先登记多个目标，再逐一结算。
    private List<(PlayerChoiceContext Context, Creature Dealer, Creature Target, bool Positive)>? pending;

    public override Task BeforeDamageReceived(PlayerChoiceContext ctx, Creature target, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (dealer?.Side == CombatSide.Enemy && target.Side == CombatSide.Player && props.IsPoweredAttack())
            (pending ??= []).Add((ctx, dealer, target, amount > 0));
        return Task.CompletedTask;
    }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerDamageVar(5), new DynamicVar("Interval", 3)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
    public override Task AfterDamageGiven(PlayerChoiceContext ctx, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        // 只消费原目标的回调，代伤、溢出和格挡不会额外计数。嵌套伤害先结算内层。
        if (pending == null || !props.IsPoweredAttack()) return Task.CompletedTask;
        int index = pending.FindLastIndex(h => h.Context == ctx && h.Dealer == dealer && h.Target == target);
        if (index < 0) return Task.CompletedTask;
        bool positive = pending[index].Positive;
        pending.RemoveAt(index);
        if (pending.Count == 0) pending = null;
        if (!positive) return Task.CompletedTask;
        hits = (hits + 1) % DynamicVars["Interval"].IntValue;
        return hits == 0 ? TriggerAsync(ctx) : Task.CompletedTask;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
                .WithNoAttackerAnim()
                .TargetingAllOpponents(CombatState)
                .WithHitVfxNode(TrapCue.OnHit(this)).Execute(ctx);
    }
}

public sealed class ReserveFood() : TriggerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    internal const int AdroitAmount = 3;

    public override void AfterCreated()
    {
        base.AfterCreated();
        if (Enchantment is null)
            CardCmd.Enchant<Adroit>(this, AdroitAmount);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        Enchantment is null && (!IsMutable || Owner is null)
            ? base.ExtraHoverTips.Concat(HoverTipFactory.FromEnchantment<Adroit>(AdroitAmount))
            : base.ExtraHoverTips;

    protected override IEnumerable<CardKeyword> OtherKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override void OnUpgrade() => DynamicVars["Energy"].UpgradeValueBy(1);
    public override Task AfterEnergySpent(CardModel card, int amount) =>
        card != this && card.Owner == Owner && amount > 0 && Owner.PlayerCombatState?.Energy == 0
            ? TriggerAsync(new BlockingPlayerChoiceContext()) : Task.CompletedTask;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PlayerCmd.GainEnergy(DynamicVars["Energy"].BaseValue, Owner);
}

public sealed class ChainTrap() : TriggerCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override Task BeforeCombatStart()
    {
        TrapCue.Warm(this);
        return base.BeforeCombatStart();
    }

    public override bool GainsBlock => true;
    private int count;
    public override void ModifyShuffleOrder(Player player, List<CardModel> cards, bool isInitialShuffle)
    {
        if (!isInitialShuffle && player == Owner && Pile?.Type == PileType.Discard)
            cards.Remove(this);
    }

    internal bool RecordTrigger() => ++count % 3 == 0;
    internal Task CountTrigger(PlayerChoiceContext ctx) => RecordTrigger() ? TriggerAsync(ctx) : Task.CompletedTask;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TriggerDamageVar(4), new TriggerBlockVar(4)];
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1);
        DynamicVars.Block.UpgradeValueBy(1);
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).WithHitVfxNode(TrapCue.OnHit(this)).Execute(ctx);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    }
}
