using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using TrainerMod.Content.Cards;

namespace TrainerMod.Patches;

// Punch Dagger uses CanEnchant for both the deck shortlist and the selection preview.
[HarmonyPatch(typeof(EnchantmentModel), nameof(EnchantmentModel.CanEnchant), typeof(CardModel))]
internal static class MomentumCommandPatch
{
    private static void Postfix(EnchantmentModel __instance, CardModel __0, ref bool __result)
    {
        if (__result && __instance is Momentum && __0 is TrainerCommandCard { Type: CardType.Attack })
            __result = false;
    }
}
