using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>新局清空「找寻方向」的待发遗物账本，避免上一局 NetId 残留。</summary>
[HarmonyPatch(typeof(RunManager), "InitializeNewRun")]
internal static class PaladinRunStartPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        try
        {
            SeekDirectionRewards.Clear();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] SeekDirection ledger clear failed: {e.Message}");
        }
    }
}
