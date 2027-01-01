using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;
using Vote = MegaCrit.Sts2.Core.Multiplayer.Game.TreasureRoomRelicSynchronizer.PlayerVote;

namespace StS2Mod.PaladinCode.Patches;

[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer))]
internal static class SquanderTreasureSkipInferencePatch
{
    private sealed class Snapshot(Player player, int slot, HashSet<ModelId> offered)
    {
        public readonly Player Player = player;
        public readonly int Slot = slot;
        public readonly int Floor = player.RunState.TotalFloor;
        public readonly HashSet<RelicModel> Owned = new(player.Relics, ReferenceEqualityComparer.Instance);
        public bool ReceivedReward(bool custom) =>
            Player.Relics.Any(r => !Owned.Contains(r) && (custom || offered.Contains(r.Id)));
        public bool CustomPick;
        public bool SeparateRewards;
        public bool TookOrChose;
        public bool Locked;
        public bool Pending;

        public Vote? Confirmed(List<Vote> votes) =>
            Slot < votes.Count && votes[Slot].voteReceived ? votes[Slot] : null;
    }

    private static readonly ConditionalWeakTable<TreasureRoomRelicSynchronizer, List<Snapshot>> Chests = new();

    // 0.111 只有一轮，0.113 记录剩余轮数，0.114 起改用从 0 开始的轮次。
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo? RoundsLeft = typeof(TreasureRoomRelicSynchronizer).GetField("_roundsLeft", Fields);
    private static readonly FieldInfo? Rounds = typeof(TreasureRoomRelicSynchronizer).GetField("_rounds", Fields);
    private static readonly FieldInfo? Round = typeof(TreasureRoomRelicSynchronizer).GetField("_currentRound", Fields);

    internal static bool LastRound(TreasureRoomRelicSynchronizer sync)
    {
        if (RoundsLeft?.GetValue(sync) is int left) return left == 1;
        if (Rounds?.GetValue(sync) is int total) return Round?.GetValue(sync) is int current && current + 1 == total;
        return true;
    }

    internal static bool Locked(TreasureRoomRelicSynchronizer sync, Player player) =>
        Chests.TryGetValue(sync, out var entries) && entries.Any(e => e.Player == player && e.Locked);

    internal static void UsePersonalChest(TreasureRoomRelicSynchronizer sync, Player player)
    {
        if (!Chests.TryGetValue(sync, out var entries)) return;
        entries.RemoveAll(entry => entry.Player == player);
    }

    // 共享三选一在 BeginRelicPicking 的后置补丁中扩充候选并建立投票。
    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.BeginRelicPicking)), HarmonyPostfix, HarmonyPriority(Priority.Last)]
    private static void CaptureSnapshot(TreasureRoomRelicSynchronizer __instance)
    {
        try
        {
            Chests.Remove(__instance);
            if (__instance.CurrentRelics is not { Count: > 0 } || RunManager.Instance.State is not { } run) return;
            Begin(__instance, run.Players);
        }
        catch (Exception e) { Warn(e); }
    }

    private static void Begin(TreasureRoomRelicSynchronizer sync, IReadOnlyList<Player> players)
    {
        if (sync.CurrentRelics is not { Count: > 0 } relics) return;
        var offered = relics.Select(r => r.Id).ToHashSet();
        var entries = new List<Snapshot>();
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player.Deck.Cards.OfType<Squander>().Any()) entries.Add(new Snapshot(player, i, offered));
        }
        if (entries.Count == 0) return;
        if (SquanderRelicChoices.Session(sync) != null)
            foreach (var entry in entries) entry.SeparateRewards = true;
        Chests.Add(sync, entries);
    }

    internal static bool AllowPick(TreasureRoomRelicSynchronizer sync, Player player, int? index, out bool sharedSkip)
    {
        sharedSkip = false;
        if (!Chests.TryGetValue(sync, out var entries) ||
            entries.Find(e => e.Player == player) is not { } entry) return true;
        if (SquanderRelicChoices.Session(sync) is not { } session) return !entry.Locked;
        entry.SeparateRewards = true;
        var vote = SquanderRelicChoices.ReadVote(session, entry.Slot, index, entry.Locked);
        sharedSkip = vote == SquanderRelicChoices.SharedVote.Skip;
        return !entry.Locked || vote == SquanderRelicChoices.SharedVote.Other;
    }

    internal static void SharedSkip(TreasureRoomRelicSynchronizer sync, Player player, List<Vote> votes)
    {
        if (!Chests.TryGetValue(sync, out var entries) ||
            entries.Find(e => e.Player == player) is not { Locked: false } entry ||
            entry.Confirmed(votes) is not { index: null } || player.RunState.TotalFloor != entry.Floor) return;
        QueueSkip(entry);
    }

    private static void QueueSkip(Snapshot entry)
    {
        Squander.OnRelicVote(entry.Player, true);
        entry.Locked = true;
        entry.Pending = true;
    }

    // 0.111 至 0.115 的 RelicsAwarded 签名不同。这里在每轮分配时读取已确认的票，
    // 避开 GetPlayerVote 对本机预测票的优先处理，也不让下一轮跳过覆盖上轮已选。
    [HarmonyPatch("AwardRelics"), HarmonyPostfix]
    private static void RecordRound(TreasureRoomRelicSynchronizer __instance, List<Vote> ____votes, bool __runOriginal)
    {
        if (!__runOriginal || !Chests.TryGetValue(__instance, out var entries)) return;
        foreach (var entry in entries)
            if (entry.Confirmed(____votes)?.index != null) entry.TookOrChose = true;
    }

    internal static void Picked(TreasureRoomRelicSynchronizer sync, Player player, List<Vote> votes, bool original,
        bool soloSkip, bool lastRound)
    {
        if (!Chests.TryGetValue(sync, out var entries)) return;
        if (!original)
        {
            // 三选一的模式协商、重试、动画同步都借用 OnPicked；拦截本身不是跳过证据。
            if (SquanderRelicChoices.HasProtocol) return;
            foreach (var entry in entries)
                if (entry.Player == player) entry.CustomPick = true;
            return;
        }
        // 原版单人跳过只置标记。多人在最后一轮收到自己的正式跳过票即可，不等其他玩家。
        if (sync.CurrentRelics == null)
        {
            if (votes.Count > 0 && votes.All(v => v.voteReceived))
                Reconcile(entries, votes, false, true, false);
        }
        else if (soloSkip || lastRound)
        {
            Reconcile(entries, votes, soloSkip, true, false, player);
        }
    }

    // OnPicked 是同步回调，变牌则必须由外层 PickRelicAction 等待。一次动作可能冲刷多张缓冲票。
    internal static async Task FinishPicks(TreasureRoomRelicSynchronizer sync, Task action)
    {
        await action;
        if (!Chests.TryGetValue(sync, out var entries)) return;
        foreach (var entry in entries)
        {
            if (!entry.Pending) continue;
            entry.Pending = false;
            if (entry.Player.RunState.TotalFloor == entry.Floor)
                await Squander.CompleteSkip(entry.Player, entry.Floor);
        }
    }

    // 单人跳过不发放遗物，原版会在 OnRoomExited 中清空该标记，必须提前读取。
    [HarmonyPatch(nameof(TreasureRoomRelicSynchronizer.OnRoomExited)), HarmonyPrefix]
    private static void InferSkipOnExit(TreasureRoomRelicSynchronizer __instance, List<Vote> ____votes,
        bool ____singleplayerSkipped)
    {
        if (!Chests.TryGetValue(__instance, out var entries)) return;
        Chests.Remove(__instance);
        bool complete = __instance.CurrentRelics == null && ____votes.Count > 0 && ____votes.All(v => v.voteReceived);
        Reconcile(entries, ____votes, ____singleplayerSkipped, complete, true);
    }

    private static void Reconcile(List<Snapshot> entries, List<Vote> votes, bool soloSkip, bool complete, bool exiting,
        Player? voter = null)
    {
        foreach (var entry in entries)
        {
            try
            {
                var player = entry.Player;
                if (entry.SeparateRewards) continue;
                if (voter != null && voter != player) continue;
                if (entry.Locked && !exiting) continue;
                if (player.RunState.TotalFloor != entry.Floor) continue;
                var vote = entry.Confirmed(votes);
                bool custom = exiting && entry.CustomPick && vote == null;
                bool skipped = entry.Locked || (complete && vote is { index: null }) ||
                    (votes.Count == 1 && soloSkip && vote == null) || custom;
                // 发放动画异步执行，离房时才核对本箱的遗物，排除开箱前的额外奖励。
                // 第三方接管分配时可能替换候选池，保守地核对所有新增遗物。
                if (entry.TookOrChose || (exiting && skipped && entry.ReceivedReward(custom))) skipped = false;
                if (skipped && !exiting) QueueSkip(entry);
                else Squander.OnRelicVote(player, skipped);
            }
            catch (Exception e) { Warn(e); }
        }
    }

    private static void Warn(Exception e) =>
        MainFile.Logger.Warn($"[{MainFile.ModId}] 傲慢核对宝箱投票失败: {e.Message}");
}
