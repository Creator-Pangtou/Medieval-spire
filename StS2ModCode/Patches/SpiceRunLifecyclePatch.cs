using HarmonyLib;
using MegaCrit.Sts2.Core.Runs; // RunManager
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 新局生命周期：开新局（单机/多人均汇入 InitializeNewRun）时清空续档缓存——
/// 香料是单局材料，每局从治愈草重新收集；续档（SetUpSaved*）不经过此方法，缓存由 Restore 填充。
/// </summary>
[HarmonyPatch(typeof(RunManager), "InitializeNewRun")]
internal static class SpiceRunLifecyclePatch
{
    [HarmonyPostfix]
    private static void ClearSpicePendingSeed()
    {
        SpiceLoadout.ClearPendingSeed();
        BlendSession.ClearTransient();
    }
}
