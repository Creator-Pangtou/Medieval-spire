using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using StS2Mod.StS2ModCode.Animation;

namespace StS2Mod.StS2ModCode.Patches;

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter._Ready))]
internal static class RestPortraitReady
{
    [HarmonyPostfix]
    private static void Postfix(NRestSiteCharacter __instance)
    {
        if (__instance.Player?.RunState is not { } run) return;
        RoomPortraits.Rest(__instance, __instance._characterIndex, run.Players.Count, run.CurrentActIndex);
    }
}

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.HideFlameGlow))]
internal static class RestPortraitDark
{
    [HarmonyPostfix]
    private static void Postfix(NRestSiteCharacter __instance) => RoomPortraits.Extinguish(__instance);
}

[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter._Ready))]
internal static class MerchantPortraitReady
{
    [HarmonyPostfix]
    private static void Postfix(NMerchantCharacter __instance)
    {
        if (__instance.GetNodeOrNull<Sprite2D>("Visuals") is not { } visual) return;
        RoomPortraits.Shop(visual, NMerchantRoom.Instance?._players?.Count ?? 1);
    }
}
