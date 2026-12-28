using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Patches;

// 所有来源都在格挡数值最终写入时转给主人。这里不再调用 GainBlock，避免二次修正。
[HarmonyPatch(typeof(Creature), "GainBlockInternal")]
internal static class BeastBlockTransferPatch
{
    private static bool Prefix(Creature __instance, decimal amount)
    {
        if (__instance.Monster is not BeastModel || __instance.PetOwner is not { } owner) return true;
        owner.Creature.GainBlockInternal(amount);
        return false;
    }
}
