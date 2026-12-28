using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace TrainerMod.Content.Powers;

public sealed class ScavengeTrainerPower : LegionPower
{
    // 千足虫尚可复活的分段与爪牙不触发。友方野兽和其他召唤物也参与判断。
    internal static bool Qualifies(Creature creature, bool prevented) =>
        !prevented && !creature.IsSecondaryEnemy && creature.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

    internal async Task HandleDeathHook(PlayerChoiceContext ctx, Creature creature, bool wasRemovalPrevented)
    {
        if (!Owner.IsAlive || Owner.Player is not { } player || !Qualifies(creature, wasRemovalPrevented)) return;
        int amount = Amount;
        Flash();
        await CreatureCmd.GainMaxHp(Owner, amount);
        await PlayerCmd.GainEnergy(amount, player);
    }
}
