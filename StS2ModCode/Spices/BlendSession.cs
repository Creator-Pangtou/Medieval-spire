#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;

namespace StS2Mod.StS2ModCode.Spices;

internal static class BlendSession
{
    // 编号、早到结果和回放由原版管理。这里只保存离开火堆时需要取消的等待。
    private static readonly Dictionary<ulong, CancellationTokenSource> Pending = new();

    internal static void ClearTransient()
    {
        Patches.BlendRestSync.Reset();
        var waits = Pending.Values.ToArray();
        Pending.Clear();
        foreach (var wait in waits) wait.Cancel();
        FreeBlendRestSiteState.Reset();
    }

    internal static bool IsSelecting(ulong id) => Pending.ContainsKey(id);

    internal static void AbortPending(ulong id, string reason)
    {
        if (!Pending.Remove(id, out var wait)) return;
        wait.Cancel();
        MainFile.Logger.Warn($"[spice-sync] 调香等待中止 player={id} {reason}");
    }

    internal static int SlotCount(Player player) =>
        player.Relics.OfType<ISachetModel>().FirstOrDefault()?.SlotCount ?? SpiceLoadout.MaxSlots;

    internal static async Task<List<ModelId?>?> ChooseAsync(Player player)
    {
        var run = RunManager.Instance;
        var sync = run.PlayerChoiceSynchronizer;
        using var wait = new CancellationTokenSource();
        if (!Pending.TryAdd(player.NetId, wait)) return null;
        try
        {
            uint id = sync.ReserveChoiceId(player);
            var owned = SpiceLoadout.Get(player).Owned.ToList();
            int count = SlotCount(player);
            var type = run.NetService.Type;
            List<int> indexes;
            if (type == NetGameType.Singleplayer || (LocalContext.IsMe(player) && type != NetGameType.Replay))
            {
                indexes = new();
                try
                {
                    if (owned.Count > 0 && NOverlayStack.Instance is { } stack)
                    {
                        BlendTrayScreen tray = new(player);
                        stack.Push(tray);
                        var slots = await tray.WaitClosed().WaitAsync(wait.Token);
                        indexes = Encode(owned, count, slots);
                    }
                }
                catch (OperationCanceledException) { } // 外部关闭界面也要同步取消。
                catch (Exception e) { MainFile.Logger.Warn($"[spice-sync] 调香界面异常，取消选择 {e}"); }
                wait.Token.ThrowIfCancellationRequested();
                sync.SyncLocalChoice(player, id, PlayerChoiceResult.FromIndexes(indexes));
            }
            else
            {
                var choice = await sync.WaitForRemoteChoice(player, id).WaitAsync(wait.Token);
                wait.Token.ThrowIfCancellationRequested();
                indexes = choice.AsIndexes();
            }
            return Decode(owned, count, indexes);
        }
        finally
        {
            if (Pending.GetValueOrDefault(player.NetId) == wait) Pending.Remove(player.NetId);
        }
    }

    // [] 表示取消。确认时每格一个整数，0 表示空槽，正数为收藏序号（从 1 开始）。
    internal static List<int> Encode(List<ModelId> owned, int count, List<ModelId?>? slots)
    {
        List<int> result = new();
        if (slots == null || slots.Count != count) return result;
        foreach (var slot in slots)
        {
            int value = slot == null ? 0 : owned.IndexOf(slot) + 1;
            if (slot != null && value == 0) return new();
            result.Add(value);
        }
        return result;
    }

    internal static List<ModelId?>? Decode(List<ModelId> owned, int count, List<int>? indexes)
    {
        if (owned.Count == 0 || count is < 1 or > SpiceLoadout.HardMaxSlots || indexes == null || indexes.Count != count)
            return null;
        List<ModelId?> slots = new(count);
        foreach (int value in indexes)
        {
            if (value < 0 || value > owned.Count) return null;
            var slot = value == 0 ? null : owned[value - 1];
            if (slot != null && slots.Contains(slot)) return null;
            slots.Add(slot);
        }
        return slots;
    }
}
