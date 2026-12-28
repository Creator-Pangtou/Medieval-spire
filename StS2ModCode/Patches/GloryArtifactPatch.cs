using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 负荣耀是攻击加成。统一修正原版对负计数器的分类，避免人工制品拦截
/// 或清除减益时移除荣耀。保留负力量、负敏捷等其他能力的原版分类。
/// </summary>
[HarmonyPatch(typeof(PowerModel), nameof(PowerModel.GetTypeForAmount))]
internal static class GloryResourceTypePatch
{
    [HarmonyPostfix]
    private static void Postfix(PowerModel __instance, ref PowerType __result)
    {
        if (__instance is GloryPower)
            __result = PowerType.Buff;
    }
}
