using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace StS2Mod.PaladinCode.Patches;

[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer))]
internal static class SquanderSkipVotePatch
{
    // 不再预测或发送已放弃玩家的改票。远端也拒绝已经入队的重复选择。
    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.PickRelicLocally)), HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static bool AllowLocalPick(TreasureRoomRelicSynchronizer __instance) =>
        RunManager.Instance?.State is not { } run || LocalContext.GetMe(run) is not { } me ||
        !SquanderTreasureSkipInferencePatch.Locked(__instance, me);

    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.OnPicked)), HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static bool AllowPick(TreasureRoomRelicSynchronizer __instance, Player player, int? index,
        out (bool LastRound, bool SharedSkip) __state)
    {
        // OnPicked 在返回前可能已经进入下一轮，先记住本票所属的轮次。
        bool allow = SquanderTreasureSkipInferencePatch.AllowPick(__instance, player, index, out bool sharedSkip);
        __state = (SquanderTreasureSkipInferencePatch.LastRound(__instance), sharedSkip);
        return allow;
    }

    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.OnPicked)), HarmonyPostfix]
    private static void Postfix(TreasureRoomRelicSynchronizer __instance, Player player,
        List<TreasureRoomRelicSynchronizer.PlayerVote> ____votes, bool __runOriginal, bool ____singleplayerSkipped,
        (bool LastRound, bool SharedSkip) __state)
    {
        if (__state.SharedSkip && !__runOriginal)
            SquanderTreasureSkipInferencePatch.SharedSkip(__instance, player, ____votes);
        else if (!SquanderTreasureSkipInferencePatch.Locked(__instance, player))
            SquanderTreasureSkipInferencePatch.Picked(__instance, player, ____votes, __runOriginal,
                ____singleplayerSkipped, __state.LastRound);
    }
}

[HarmonyPatch(typeof(PickRelicAction), "ExecuteAction")]
internal static class SquanderPickActionPatch
{
    [HarmonyPostfix]
    private static void Postfix(PickRelicAction __instance, ref Task __result)
    {
        var sync = __instance.TestSynchronizer ?? RunManager.Instance?.TreasureRoomRelicSynchronizer;
        if (sync != null) __result = SquanderTreasureSkipInferencePatch.FinishPicks(sync, __result);
    }
}
