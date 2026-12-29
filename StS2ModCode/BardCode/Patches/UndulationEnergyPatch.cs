using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Patches;

// SetEnergy already awaits one of these commands. Keep the original command and
// its energy modifiers intact, and include block resolution in the returned task.
[HarmonyPatch]
internal static class UndulationEnergyPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var name in new[] { nameof(PlayerCmd.GainEnergy), nameof(PlayerCmd.LoseEnergy) })
            yield return AccessTools.Method(typeof(PlayerCmd), name, [typeof(decimal), typeof(Player)]);
    }

    private static void Postfix(Player __1, ref Task __result)
    {
        if (__1.Creature.GetPower<UndulationPower>() is { } power)
            __result = Finish(__result, power);
    }

    private static async Task Finish(Task command, UndulationPower power)
    {
        await command;
        await power.Drain();
    }
}
