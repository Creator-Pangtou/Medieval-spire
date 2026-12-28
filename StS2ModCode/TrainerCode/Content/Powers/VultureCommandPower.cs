using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Monsters;
using TrainerMod.Systems;

namespace TrainerMod.Content.Powers;

public sealed class VultureCommandPower : BeastCommandPower
{
    private int inheritedRanks;
    private int upgradedRanks;

    internal override bool HasRank(int rank) => base.HasRank(rank) || (inheritedRanks & (1 << rank)) != 0;

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            foreach (var tip in base.ExtraHoverTips) yield return tip;
            for (int i = 1; i <= 3; i++)
                if (i != Rank && HasRank(i))
                    yield return TrainerHoverTips.Position(i, (upgradedRanks & (1 << i)) != 0);
        }
    }

    internal bool CanInherit(Creature fallen) =>
        fallen != Owner && fallen.Monster is BeastModel && fallen.PetOwner is { } player && player == Owner.PetOwner;

    internal PowerModel? CopyEffect(PowerModel original)
    {
        if (original is BeastCommandPower trait)
        {
            // Keep the physical formation unchanged. Opening bonuses have already resolved.
            if (trait.Rank > 0)
            {
                inheritedRanks |= 1 << trait.Rank;
                if (trait.Enhanced) upgradedRanks |= 1 << trait.Rank;
            }
            Threshold = System.Math.Min(Threshold, trait.Threshold);
            if (trait is ExperimentStagePower { Stage: < 3 } or VultureCommandPower) return null;
        }
        if (original.StackType == PowerStackType.Single &&
            PowerCmd.FindExistingInstanceForStacking(original, Owner, original.Applier) != null) return null;
        var copy = (PowerModel)original.MutableClone();
        if (copy is BeastCommandPower inherited) inherited.AsInheritedTrait();
        return copy;
    }

    internal override async Task HandleDeathHook(PlayerChoiceContext ctx, Creature creature,
        bool wasRemovalPrevented)
    {
        // Only the last life counts for both inheritance and the global Instinct gain.
        if (wasRemovalPrevented || BeastCommands.GetCommandPower(creature) is ExperimentStagePower { Stage: < 3 }) return;
        if (creature == Owner)
        {
            await base.HandleDeathHook(ctx, creature,
                false);
            return;
        }
        if (!Owner.IsAlive || Owner.PetOwner is not { } player || !player.Creature.IsAlive) return;
        if (CanInherit(creature))
        {
            // Death hooks run before native power cleanup. Never reparent a dead pet's power.
            foreach (var original in creature.Powers.ToArray())
            {
                if (!Owner.IsAlive) return;
                if (CopyEffect(original) is not { } copy) continue;
                await PowerCmd.Apply(ctx, copy, Owner, original.Amount, original.Applier, null, silent: true);
                if (copy.Owner != Owner) continue;
                copy.SkipNextDurationTick = original.SkipNextDurationTick;
                if (copy is ThreeHeadsPower) RefreshHeadReplay();
                if (copy is HawkCommandPower) ApplyHawkToCurrentCommand();
            }
        }
        if (Owner.IsAlive)
            await InstinctEngine.Grant(ctx, player, c => c == Owner ? 3 : 0);
    }
}
