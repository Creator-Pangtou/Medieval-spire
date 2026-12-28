using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Systems;

namespace TrainerMod.Content.Powers;

public sealed class BoarCommandPower : BeastCommandPower { }
public sealed class RatCommandPower : BeastCommandPower { }
public sealed class TurtleCommandPower : BeastCommandPower { }
public sealed class RabbitCommandPower : BeastCommandPower
{
    private int draws;
    internal bool CountDraw()
    {
        if (++draws < 3) return false;
        draws = 0;
        return true;
    }

    public override Task AfterCardDrawn(PlayerChoiceContext ctx, CardModel card, bool fromHandDraw)
    {
        if (Owner.PetOwner is not { } player || card.Owner != player || !Owner.IsAlive || !CountDraw())
            return Task.CompletedTask;
        return InstinctEngine.Grant(ctx, player, c => c == Owner ? 1 : 0);
    }
}
public sealed class StitchedCommandPower : BeastCommandPower { }
public sealed class FoxCommandPower : BeastCommandPower { }
public sealed class LionCommandPower : BeastCommandPower
{
    internal const int ActionCost = 4;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("InstinctCost", ActionCost)];
    public override int Threshold
    {
        get => DynamicVars["InstinctCost"].IntValue;
        internal set => DynamicVars["InstinctCost"].BaseValue = value;
    }

    // The vulture inherits the gain, but still pays its own action cost.
    protected override string SmartDescriptionLocKey =>
        Inherited ? Id.Entry + ".inheritedDescription" : base.SmartDescriptionLocKey;
}
public sealed class ElephantCommandPower : BeastCommandPower { }
