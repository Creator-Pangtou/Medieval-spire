using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using TrainerMod.UI;
using TrainerMod.Systems;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Content.Monsters
{
    public sealed class ExperimentModel() : LegionBeast(BaseHealth, 1f)
    {
        internal const int BaseHealth = 7;
        public override PowerModel CreateCommandPower() => ModelDb.Power<Powers.ExperimentCommandPower>().ToMutable();
        public override NCreatureVisuals? CreateCustomVisuals() => CombatVisuals.Create("experiment", .41f, 223, 124);
        public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        {
            var animator = base.SetupCustomAnimationStates(controller);
            animator?.AddAnyState("Revive", new AnimState("revive") { NextState = new AnimState("idle_loop", true) }, () => Ancient == null);
            animator?.AddAnyState("Revive", new AnimState("idle_loop", true), () => Ancient != null);
            return animator;
        }
    }
}

namespace TrainerMod.Content.Powers
{
    public sealed class ExperimentCommandPower : ExperimentStagePower
    {
        internal override int Stage => 1;
    }

    public sealed class TwoHeadsPower : ExperimentStagePower
    {
        internal override int Stage => 2;
    }

    public sealed class ThreeHeadsPower : ExperimentStagePower
    {
        internal override int Stage => 3;
    }

    public abstract class ExperimentStagePower : BeastCommandPower
    {
        internal abstract int Stage { get; }
        private int? fallenTurn;
        internal bool CanRevive => !Inherited && Stage < 3 && Owner.PetOwner?.Creature.IsAlive == true && Owner.MaxHp > 0;
        public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature) => creature != Owner || !CanRevive;
        public override bool ShouldPowerBeRemovedAfterOwnerDeath() => !CanRevive;
        // Keep existing instances and their counters, without reapplying their effects.
        public override bool ShouldPowerBeRemovedOnDeath(PowerModel power) => power.Owner != Owner || !CanRevive;
        public override bool ShouldAllowHitting(Creature creature) => creature != Owner || Owner.IsAlive;

        internal override Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature,
            bool wasRemovalPrevented)
        {
            if (Inherited || creature != Owner || wasRemovalPrevented) return Task.CompletedTask;
            if (!CanRevive) return base.HandleDeathHook(choiceContext, creature,
                false);
            fallenTurn ??= Owner.PetOwner!.PlayerCombatState!.TurnNumber;
            if (!TestMode.IsOn && CombatManager.Instance.IsInProgress) CommandSlotBar.Forget(creature);
            return Task.CompletedTask;
        }

        public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
            IReadOnlyList<Creature> participants, ICombatState combatState)
        {
            if (side != CombatSide.Player || fallenTurn is not int died || Owner.PetOwner is not {} player ||
                !participants.Contains(player.Creature) || player.PlayerCombatState is not {} pcs ||
                pcs.TurnNumber <= died || !CanRevive || Owner.IsAlive) return;

            fallenTurn = null;
            ExperimentStagePower next = Stage == 1
                ? (TwoHeadsPower)ModelDb.Power<TwoHeadsPower>().ToMutable()
                : (ThreeHeadsPower)ModelDb.Power<ThreeHeadsPower>().ToMutable();
            int health = ExperimentModel.BaseHealth + next.Stage - 1;
            await CreatureCmd.SetMaxHp(Owner, health);
            if (!TestMode.IsOn && CombatManager.Instance.IsInProgress)
            {
                try
                {
                    var node = NCombatRoom.Instance?.GetCreatureNode(Owner);
                    if (node?.Visuals.GetNodeOrNull<Node2D>("%Visuals") is {} sprite && sprite.IsClass("SpineSprite"))
                    {
                        if (node.DeathAnimationTask is { IsCompleted: false } death) await death;
                        node.DeathAnimationTask = null;
                        if (Owner.Monster is BeastModel { Ancient: { } form })
                            form.Bind(node, restart: true);
                        else
                            sprite.Call("set_skeleton_data_res", CombatVisuals.Skeleton($"experiment_{next.Stage}"));
                    }
                }
                catch (Exception e) { Log.Warn($"[TrainerMod] Experiment stage {next.Stage}: {e.Message}", 2); }
            }
            await CreatureCmd.SetCurrentHp(Owner, health);
            await PowerCmd.Apply(choiceContext, next, Owner, 1, Owner, null, silent: true);
            TransferCommandStateTo(next);
            await PowerCmd.Remove(this);
            if (!TestMode.IsOn && CombatManager.Instance.IsInProgress)
            {
                BeastLayout.ArrangeOne(Owner);
                CommandSlotBar.Refresh(Owner);
                await Cmd.Wait(2.1f);
            }
        }
    }
}
