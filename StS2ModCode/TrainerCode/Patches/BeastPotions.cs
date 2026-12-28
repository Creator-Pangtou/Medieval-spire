using System;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Potions;
using TrainerMod.Content;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Patches;

internal static class BeastPotions
{
    // AnyPlayer also covers effects that require target.Player, a hand, or a deck.
    internal static bool Supports(PotionModel potion) =>
        potion.TargetType == TargetType.AnyPlayer && potion is
            StrengthPotion or DexterityPotion or FlexPotion or SpeedPotion or FyshOil or
            LiquidBronze or HeartOfIron or GhostInAJar or LuckyTonic or RegenPotion or BloodPotion;

    internal static bool CanGive(PotionModel potion, Creature? beast) =>
        beast is { Monster: BeastModel, IsAlive: true, PetOwner: { } trainer, CombatState: { } combat } &&
        potion.IsMutable && potion.Owner == trainer && trainer.Character is Trainer &&
        trainer.Creature.IsAlive && trainer.Creature.CombatState == combat && combat.Allies.Contains(beast) &&
        Supports(potion);

    internal static bool HasTarget(PotionModel potion) =>
        potion.IsMutable && Supports(potion) && potion.Owner?.Creature.CombatState is { } combat &&
        combat.Allies.Any(c => CanGive(potion, c));

    // NPotionHolder starts targeting with its own ShouldCancelTargeting delegate.
    // Read it from this selection only, so cancellation cannot leak into card targeting.
    private static readonly AccessTools.FieldRef<NTargetManager, Func<bool>?> ExitCondition =
        AccessTools.FieldRefAccess<NTargetManager, Func<bool>?>("_exitEarlyCondition");
    private static readonly AccessTools.FieldRef<NTargetManager, TargetMode> Mode =
        AccessTools.FieldRefAccess<NTargetManager, TargetMode>("_targetMode");

    internal static PotionModel? Selected(NTargetManager manager, bool mouseOnly = false) =>
        manager.IsInSelection && (!mouseOnly || Mode(manager) == TargetMode.ClickMouseToTarget) &&
        ExitCondition(manager)?.Target is NPotionHolder holder ? holder.Potion?.Model : null;
}

[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.CanThrowAtAlly))]
internal static class BeastPotionThrowPatch
{
    private static void Postfix(PotionModel __instance, ref bool __result)
    {
        if (!__result && CombatManager.Instance.IsInProgress && BeastPotions.HasTarget(__instance))
            __result = true;
    }
}

[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.IsValidTarget))]
internal static class BeastPotionValidationPatch
{
    private static void Postfix(PotionModel __instance, Creature? target, ref bool __result)
    {
        if (target?.Monster is BeastModel && __instance.TargetType == TargetType.AnyPlayer)
            __result = BeastPotions.CanGive(__instance, target);
    }
}
