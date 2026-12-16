using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Utils;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.ScholarCode.Powers;

public sealed class WisdomPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power == this && Owner.Player is { } player) WisdomVisuals.RefreshHandSpells(player);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (oldOwner.Player is { } player) WisdomVisuals.RefreshHandSpells(player);
        return Task.CompletedTask;
    }
}
