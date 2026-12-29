using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using TrainerMod.Systems;

namespace TrainerMod.Content.Powers;

// A separate, inheritable trait. The original beast still owns the only command slot.
public abstract class AncientBeastPower : TrainerPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => true;
    internal virtual Task AfterAction(PlayerChoiceContext ctx) => Task.CompletedTask;
}

public sealed class AllosaurusPower : AncientBeastPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Instinct];
    internal override Task AfterAction(PlayerChoiceContext ctx) =>
        Owner.PetOwner is { } player ? InstinctEngine.Grant(ctx, player, _ => 1) : Task.CompletedTask;
}

public sealed class PteranodonPower : AncientBeastPower
{
    internal override async Task AfterAction(PlayerChoiceContext ctx)
    {
        if (Owner.PetOwner is { } player) await CardPileCmd.Draw(ctx, 2, player);
    }
}

public sealed class DiplodocusPower : AncientBeastPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Instinct];
    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Owner || delta >= 0 || Owner.PetOwner is not { } player) return Task.CompletedTask;
        int loss = (int)-delta;
        if (Owner.IsAlive)
            return InstinctEngine.Grant(new BlockingPlayerChoiceContext(), player, c => c == Owner ? loss : 0);
        // A reviving experiment keeps its meter but cannot act while down.
        if (BeastCommands.GetCommandPower(Owner) is ExperimentStagePower { CanRevive: true } stage)
            stage.Instinct += loss;
        return Task.CompletedTask;
    }
}
