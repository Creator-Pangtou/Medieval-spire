using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 「傲慢」多人跳过宝箱的**兜底判据**（兼容接管宝箱 UI 的第三方模组，如 RelicRewardChoices）。
///
/// 主判据 <see cref="SquanderSkipVotePatch"/> 只认本体
/// <c>TreasureRoomRelicSynchronizer.OnPicked(player, null)</c>。宝箱遗物展示一旦被第三方模组
/// 接管（SharedDraft 等），玩家点「跳过」就不走本体投票：既不调 <c>OnPicked(null)</c>，
/// 甚至会用本体 action 传自己的索引——傲慢永远收不到跳过记录（2026-12-06 玩家日志实锤：
/// 宝箱频繁出现 <c>shared chest final unclaimed</c>，而我们的投票日志全是 跳过=False）。
///
/// 通用判据：**离开宝箱房时，该玩家没有获得本次宝箱的任何一件新遗物 = 跳过了宝箱**。
///  · <c>BeginRelicPicking</c> 生成本次宝箱遗物时，为牌组里有「傲慢」的玩家快照其已有遗物；
///  · <c>OnRoomExited</c>（<c>TreasureRoom.Exit</c> 触发，各端都会执行，此时楼层尚未 +1）时，
///    若玩家遗物列表没有任何新增 → 按跳过记录；
///  · 拿到遗物（含安慰奖）不算跳过；空箱（0 件）不记录；楼层已变（不是本次宝箱退出）不记录。
///
/// 判定只读玩家遗物列表（各端由同步命令保持一致），写入也走
/// <see cref="Squander.OnRelicVote"/>，与主判据同口径。
/// </summary>
[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer))]
internal static class SquanderTreasureSkipInferencePatch
{
    private sealed class ChestSnapshot
    {
        public int Floor;
        public HashSet<ModelId> OwnedBefore = [];
    }

    private static readonly Dictionary<ulong, ChestSnapshot> Snapshots = new();

    /// <summary>
    /// 宝箱遗物生成时（可能先有一次 0 件的空会话，那一次不记）给相关玩家拍快照。
    /// </summary>
    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.BeginRelicPicking)), HarmonyPostfix]
    private static void CaptureSnapshot()
    {
        try
        {
            Snapshots.Clear();

            if (RunManager.Instance?.State is not { } runState) return;
            IReadOnlyList<RelicModel>? current =
                RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics;
            if (current is not { Count: > 0 }) return;

            foreach (Player player in runState.Players)
            {
                if (PileType.Deck.GetPile(player)?.Cards.OfType<Squander>().Any() != true)
                    continue;

                Snapshots[player.NetId] = new ChestSnapshot
                {
                    Floor = player.RunState.TotalFloor,
                    OwnedBefore = player.Relics.Select(r => r.Id).ToHashSet()
                };
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 傲慢宝箱跳过兜底记录失败: {e.Message}");
        }
    }

    /// <summary>
    /// 离开宝箱房时逐玩家判定：本次宝箱期间没有任何新遗物 → 视为跳过。
    /// </summary>
    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.OnRoomExited)), HarmonyPostfix]
    private static void InferSkipOnExit()
    {
        try
        {
            if (Snapshots.Count == 0) return;
            if (RunManager.Instance?.State is not { } runState) return;

            foreach (Player player in runState.Players)
            {
                if (!Snapshots.TryGetValue(player.NetId, out ChestSnapshot? snapshot))
                    continue;
                //楼层已经变过 = 不是这次宝箱房的退出，不记。
                if (player.RunState.TotalFloor != snapshot.Floor)
                    continue;
                if (PileType.Deck.GetPile(player)?.Cards.OfType<Squander>().Any() != true)
                    continue;

                //本次宝箱期间拿到了任何新遗物（含安慰奖 / 第三方 UI 发的奖励）就不算跳过。
                bool gainedRelic = player.Relics.Any(r => !snapshot.OwnedBefore.Contains(r.Id));
                if (gainedRelic)
                    continue;

                Squander.OnRelicVote(player, skipped: true);
                MainFile.Logger.Info(
                    $"[{MainFile.ModId}] 傲慢兜底：离开宝箱房时未获得新遗物，按跳过宝箱记录"
                    + $"（玩家 {player.NetId} 楼层 {snapshot.Floor}）");
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 傲慢宝箱跳过兜底判定失败: {e.Message}");
        }
        finally
        {
            Snapshots.Clear();
        }
    }
}
