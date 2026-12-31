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
using System.Runtime.CompilerServices;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Piles;
using TrainerMod.Content.Relics;
using TrainerMod.UI;

namespace TrainerMod.Systems;

// 一次发放先写入所有点数。出队期间只入队，不嵌套执行指令。
internal sealed class ActionQueue<T> where T : class
{
    private readonly Queue<T> pending = new();
    private readonly HashSet<T> queued = new(ReferenceEqualityComparer.Instance);
    private T? current;
    public void Offer(T actor)
    {
        if (!ReferenceEquals(actor, current) && queued.Add(actor)) pending.Enqueue(actor);
    }
    public async Task Drain(Func<T,bool> ready, Func<T,Task<bool>> run)
    {
        if (current != null) return;
        try
        {
            // 多张条件反射与兴奋可能无限互相触发。到上限只停止本轮结算，不清空本能。
            int remaining = 128;
            while (remaining > 0 && pending.TryDequeue(out var actor))
            {
                queued.Remove(actor);
                if (!ready(actor)) continue;
                remaining--;
                current = actor;
                bool ok = await run(actor);
                current = null;
                if (ok && ready(actor)) Offer(actor);
            }
        }
        finally { current = null; pending.Clear(); queued.Clear(); }
    }
}

internal static class InstinctEngine
{
    private sealed class CombatData
    {
        public int LastDelivery = -1;
        public int Triggers;
        public int Claws;
        public int ActionTurn = -1;
        public int Actions;
        public readonly ActionQueue<Creature> Queue = new();
    }
    private static readonly ConditionalWeakTable<object,CombatData> Data = new();
    private static CombatData State(Player owner) => Data.GetOrCreateValue(owner.PlayerCombatState!);
    public static int Amount<T>(Player player) where T : PowerModel =>
        player.Creature.Powers.OfType<T>().Sum(p => p.Amount);

    internal static int EndGain(BeastCommandPower power, int round) => (power.HasTrait<WolfCommandPower>() ? 2 : 0) +
        (power.HasTrait<ExperimentStagePower>() ? 3 : 0) +
        (power.HasTrait<RatCommandPower>() ? round : 0) +
        (power.HasTrait<TurtleCommandPower>() && round % 2 == 0 ? 3 : 0);

    public static Task Random(PlayerChoiceContext ctx, Player owner, int points)
    {
        var beasts = BeastCommands.GetBeasts(owner);
        if (beasts.Count == 0 || points <= 0) return Task.CompletedTask;
        var choice = owner.RunState.Rng.CombatTargets.NextItem(beasts);
        return Grant(ctx, owner, c => c == choice ? points : 0);
    }

    private static bool Ready(Creature c) =>
        c.IsAlive && !CombatManager.Instance.IsOverOrEnding &&
        BeastCommands.GetCommandPower(c) is { } slot && CanExecute(slot);

    internal static bool CanExecute(BeastCommandPower slot) =>
        slot.Instinct >= slot.Threshold &&
        slot.Peek(0)?.LiveCard is TrainerCommandCard card &&
        card.Pile?.Type == CommandPile.CommandPileType &&
        // 实验体复活期间仍在场，但不能被命中。入队、出队和连续行动均重新检查。
        (card.Type != CardType.Attack || card.Owner.Creature.CombatState?.HittableEnemies.Count > 0);

    public static Task Grant(PlayerChoiceContext ctx, Player owner, Func<Creature,int> points)
    {
        if (owner.PlayerCombatState == null || owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;
        var q = State(owner).Queue;
        foreach (var c in BeastCommands.GetBeasts(owner))
        {
            if (BeastCommands.GetCommandPower(c) is not { } power) continue;
            int delta = points(c);
            if (delta > 0)
            {
                power.Instinct += delta;
                CommandSlotBar.UpdateMeter(c);
            }
            if (Ready(c)) q.Offer(c);
        }
        return q.Drain(Ready, beast => Act(ctx,owner,beast));
    }

    private static async Task<bool> Act(PlayerChoiceContext ctx, Player owner, Creature beast)
    {
        if (!await BeastCommands.ExecuteSlot(ctx, owner, beast)) return false;
        foreach (var patch in owner.Relics.OfType<EyePatchTrainer>().Where(r => !r.IsMelted).ToArray())
            await patch.AfterAction();
        if (CombatManager.Instance.IsOverOrEnding || owner.PlayerCombatState == null) return true;
        RecordAction(owner);
        // ExecuteSlot has already finished every replay of this action.
        foreach (var trait in beast.Powers.OfType<AncientBeastPower>().ToArray())
        {
            if (!beast.IsAlive || CombatManager.Instance.IsOverOrEnding || owner.PlayerCombatState == null) return true;
            await trait.AfterAction(ctx);
        }
        if (CombatManager.Instance.IsOverOrEnding || owner.PlayerCombatState == null) return true;
        if (beast.IsAlive && beast.HasPower<StitchedCommandPower>()) await StitchedModel.ChangeCommand(owner, beast);
        if (beast.HasPower<TurtleCommandPower>() && owner.Creature.CombatState is { } combat)
            foreach (var ally in combat.Allies.Where(a => a.IsAlive).ToList())
                await CreatureCmd.GainBlock(ally, 2, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null);
        await Grant(ctx, owner, c => c != beast && c.HasPower<LionCommandPower>() ? 2 : 0);
        foreach (var card in owner.PlayerCombatState.AllCards.OfType<ExcitementTrainer>().ToList())
            await card.CountAction(ctx);
        return true;
    }

    internal static int DeliveryGain(bool isTarget, bool replaced, int swift, Creature? beast, int spent) =>
        (isTarget ? swift + (replaced ? 1 : 0) : 0) +
        (beast?.HasPower<FoxCommandPower>() == true ? 2 : 0) + (beast?.HasPower<ElephantCommandPower>() == true ? spent : 0);

    internal static async Task Delivered(PlayerChoiceContext ctx, Player player, Creature beast, int spent, bool replaced)
    {
        if (player.PlayerCombatState == null || player.Creature.CombatState is not { } combat) return;
        var state = State(player);
        int swift = state.LastDelivery == combat.RoundNumber ? 0 : Amount<SwiftOrdersPower>(player);
        state.LastDelivery = combat.RoundNumber;
        int volley = Amount<StoneTossPower>(player);
        if (volley > 0)
            await StS2Mod.StS2ModCode.Compat.EngineCompat.DamageAsync(ctx, combat.HittableEnemies.ToList(), volley, ValueProp.Unpowered, player.Creature, null, null);
        await Grant(ctx, player, c => DeliveryGain(c == beast, replaced, swift, c, spent));
    }

    internal static int TriggerGain(BeastCommandPower? power, int selectedBonus) =>
        (power?.HasTrait<HawkCommandPower>() == true ? 1 : 0) + selectedBonus;

    // 一次行动可能执行多次指令，后发只在整次行动成功时减费一次。
    internal static int ActionsThisTurn(Player player)
    {
        if (player.PlayerCombatState is not { } combat) return 0;
        var data = State(player);
        return data.ActionTurn == combat.TurnNumber ? data.Actions : 0;
    }

    internal static void RecordAction(Player player)
    {
        var combat = player.PlayerCombatState!;
        var data = State(player);
        data.Actions = ActionsThisTurn(player) + 1;
        data.ActionTurn = combat.TurnNumber;
        foreach (var card in combat.Hand.Cards.OfType<FollowUpTrainer>().ToArray())
            card.InvokeEnergyCostChanged();
    }

    internal static int ClawsUsed(Player player) => player.PlayerCombatState == null ? 0 : State(player).Claws;

    internal static void RecordClaw(Player player)
    {
        if (player.PlayerCombatState is not { } combat) return;
        State(player).Claws++;
        foreach (var claw in combat.AllCards.OfType<FrenziedClawTrainer>()) claw.SyncDamage();
        foreach (var beast in BeastCommands.GetBeasts(player))
            if (BeastCommands.GetCommandPower(beast)?.Peek(0)?.LiveCard is FrenziedClawTrainer live)
                live.SyncDamage();
    }

    internal static int TriggerCount(Player player) => player.PlayerCombatState == null ? 0 : State(player).Triggers;

    internal static void RecordTrigger(Player player)
    {
        State(player).Triggers++;
        foreach (var card in player.PlayerCombatState!.Hand.Cards.OfType<HarvestTrainer>().ToArray())
            card.InvokeEnergyCostChanged();
    }

    internal static async Task Triggered(PlayerChoiceContext ctx, Player player)
    {
        if (player.PlayerCombatState == null) return;
        RecordTrigger(player);
        foreach (var spear in player.Relics.OfType<SpearTrainer>().Where(r => !r.IsMelted).ToArray())
            await spear.AfterTrigger(ctx);
        foreach (var income in player.Creature.Powers.OfType<PassiveIncomeTrainerPower>().ToArray())
            await income.CountTriggerAsync();
        foreach (var harvest in player.Creature.Powers.OfType<SharedHarvestTrainerPower>().ToArray())
            await harvest.CountTriggerAsync();
        int reflex = Amount<ReflexTrainerPower>(player);
        var beasts = BeastCommands.GetBeasts(player);
        var chosen = reflex > 0 && beasts.Count > 0 ? player.RunState.Rng.CombatTargets.NextItem(beasts) : null;
        await Grant(ctx, player, c => TriggerGain(BeastCommands.GetCommandPower(c), c == chosen ? reflex : 0));
    }

    internal static async Task InitialCommand(PlayerChoiceContext ctx, Player owner, PrimalFormPower power)
    {
        var player = owner.Creature;
        if (CommandPile.Resolve(owner) == null || LegionEffects.RandomCommand(owner) is not { } card) return;
        power.Set(0,new BeastCommandPower.Slot { LiveCard = card, CardId = card.Id });
        // 自定义牌堆不依赖原版 IsCombatPile 白名单，保留生成记录和生成钩子。
        var combat = player.CombatState!;
        CombatManager.Instance.History.CardGenerated(combat, card, owner);
        await CardPileCmd.Add(card, CommandPile.CommandPileType, CardPilePosition.Top, null, false);
        if (card.Pile?.Type == CommandPile.CommandPileType)
            await MegaCrit.Sts2.Core.Hooks.Hook.AfterCardGeneratedForCombat(combat, card, owner);
        if (card.Pile?.Type != CommandPile.CommandPileType) power.Take(0);
        CommandSlotBar.Refresh(player);
        await Grant(ctx, owner, _ => 0);
    }
}
