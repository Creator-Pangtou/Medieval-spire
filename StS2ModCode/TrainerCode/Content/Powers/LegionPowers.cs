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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using TrainerMod.Content.Cards;

namespace TrainerMod.Content.Powers;

public abstract class LegionPower : TrainerPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

public sealed class NextTurnTangledPower : LegionPower
{
    public override PowerType Type => PowerType.Debuff;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<TangledPower>()];

    public override async Task AfterEnergyReset(Player player)
    {
        var owner = Owner;
        if (player != owner.Player) return;
        int stacks = Amount;
        await PowerCmd.Remove(this);
        await PowerCmd.Apply<TangledPower>(new BlockingPlayerChoiceContext(), owner, stacks, owner, null);
    }
}

public sealed class TakeCoverTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Command];

    // Bind one charge to the whole attack, including every hit and target.
    internal TrainerCommandCard? ActiveCommand { get; set; }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        Amount > 0 && props.IsPoweredAttack() && dealer != null &&
        cardSource is TrainerCommandCard { Type: CardType.Attack } command && command.Owner.Creature == Owner &&
        (command == ActiveCommand || command.PreviewActor == dealer) ? 2m : 1m;
}

public sealed class PursuitPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];
    public override PowerType Type => PowerType.Debuff;
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && props.IsPoweredAttack() && dealer != null &&
        BeastCommands.IsOwnedBeast(dealer, dealer.PetOwner ?? dealer.Player) ? 1.5m : 1m;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner)) await PowerCmd.Decrement(this);
    }

    // A mark belongs to the enemy. Multiple stacks extend duration, not target weight.
    internal static IReadOnlyList<Creature> Candidates(IReadOnlyList<Creature> enemies)
    {
        var marked = enemies.Where(enemy => enemy.GetPower<PursuitPower>() != null).ToList();
        return marked.Count > 0 ? marked : enemies;
    }

    internal static Creature? FixedTarget(Player player)
    {
        if (player.Creature.CombatState is not { } combat) return null;
        var targets = Candidates(combat.HittableEnemies);
        return targets.Count == 1 ? targets[0] : null;
    }

    public static Creature? Select(Player player)
    {
        if (player.Creature.CombatState is not { } combat) return null;
        var targets = Candidates(combat.HittableEnemies);
        if (targets.Count == 0) return null;
        if (targets.Count == 1 && targets[0].GetPower<PursuitPower>() != null) return targets[0];
        return player.RunState.Rng.CombatTargets.NextItem(targets);
    }
}

public sealed class ForelimbPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<AmbushTrainer>();

    private void Update(CardModel card)
    {
        if (card is ClawCommand claw && card.Owner == Owner.Player)
            card.DynamicVars["Hits"].BaseValue = claw.NativeHits + Amount;
    }
    public override Task AfterPowerAmountChanged(PlayerChoiceContext ctx, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this && Owner.Player?.PlayerCombatState is { } state)
        {
            foreach (var card in state.AllCards) Update(card);
            foreach (var pet in BeastCommands.GetBeasts(Owner.Player))
                if (BeastCommands.GetCommandPower(pet) is { } commands)
                    for (int i = 0; i < commands.PeekCount(); i++)
                        if (commands.Peek(i)?.LiveCard is { } live) Update(live);
        }
        return Task.CompletedTask;
    }
    public override Task AfterCardEnteredCombat(CardModel card) { Update(card); return Task.CompletedTask; }
}

public sealed class SwiftOrdersPower : LegionPower {
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command,TrainerHoverTips.Beasts,TrainerHoverTips.Instinct];
 }

public sealed class BloodthirstTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (delta >= 0 || Owner.IsDead || Owner.CombatState is not { } state) return;
        for (int i = 0; i < Amount; i++)
        {
            var ally = Owner.Player!.RunState.Rng.CombatTargets.NextItem(state.Allies.Where(c => c.IsAlive).ToList());
            if (ally != null) await PowerCmd.Apply<StrengthPower>(new BlockingPlayerChoiceContext(), ally, 1, Owner, null);
        }
    }
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext ctx, Player player)
    {
        if (player == Owner.Player) await PowerCmd.Remove(this);
    }
}

public sealed class WatchFirePower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (delta < 0 && Owner.IsAlive) await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class PrimalWildnessPower : LegionPower
{
    internal async Task AfterCommandExecuted(PlayerChoiceContext ctx)
    {
        if (!Owner.IsAlive || Owner.Player is not { } player || Owner.CombatState is not { } combat) return;
        var enemies = combat.HittableEnemies.Where(c => c.IsAlive).ToList();
        if (enemies.Count == 0 || player.RunState.Rng.CombatTargets.NextItem(enemies) is not { } enemy) return;

        Flash();
        await CreatureCmd.Damage(ctx, enemy, Amount, ValueProp.Unblockable | ValueProp.Unpowered, Owner, null, null);
    }
}

public sealed class IceTrapStrengthPower : TemporaryStrengthPower, ICustomPower
{
    public string CustomPackedIconPath => TrainerPowerIcons.PathFor(this, false);
    public string CustomBigIconPath => TrainerPowerIcons.PathFor(this, true);
    public string CustomBigBetaIconPath => CustomBigIconPath;
    public override AbstractModel OriginModel => ModelDb.Card<IceTrap>();
    protected override bool IsPositive => false;
}
