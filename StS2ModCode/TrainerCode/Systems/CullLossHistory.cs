using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Cards;

namespace TrainerMod.Systems;

// Count once per HP event, even if no player has Cull yet.
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCurrentHpChanged))]
internal static class CullLossHistory
{
    private sealed class Counter { internal int Losses; }
    private static readonly ConditionalWeakTable<ICombatState, Counter> History = new();

    private static void Prefix(ICombatState? __1, decimal __3)
    {
        if (__1 != null && __3 < 0) History.GetOrCreateValue(__1).Losses++;
    }

    internal static int Count(ICombatState combat) =>
        History.TryGetValue(combat, out var count) ? count.Losses : 0;
}

// Newly generated cards may be previewed before they enter a pile.
[HarmonyPatch(typeof(CombatState), "AddCard", new[] { typeof(CardModel) })]
internal static class CullGeneration
{
    private static void Postfix(CombatState __instance, CardModel __0)
    {
        if (__0 is CullTrainer cull) cull.SyncCost(__instance);
    }
}
