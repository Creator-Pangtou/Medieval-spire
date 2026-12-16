#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Patches;

// The owner's full state must agree BEFORE vanilla can clear all rest options.
// Only align the initial inventory and rules. The choice itself uses PlayerChoiceSynchronizer.
[HarmonyPatch(typeof(RestSiteSynchronizer), nameof(RestSiteSynchronizer.ChooseLocalOption))]
internal static class BlendRestSync
{
    private sealed class Request
    {
        internal readonly HashSet<ulong> Confirmed = new();
        internal readonly HashSet<ulong> Waiting = new();
        internal readonly TaskCompletionSource<bool> Done =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly Guid Token = Guid.NewGuid();
        internal string Expected = "";
    }

    private static Request? pending;
    private static bool invoking;
    private static readonly Dictionary<ulong, Guid> Applied = new();
    private static readonly HashSet<(ulong, Guid)> Superseded = new();

    internal static void Reset()
    {
        pending?.Done.TrySetResult(false);
        pending = null;
        Applied.Clear();
        Superseded.Clear();
    }

    private static string Options(RestSiteSynchronizer sync, Player player)
        => $"native1|{BlendSession.SlotCount(player)}|{SpiceInterop.GetBossEquipCap(player)}|" +
           string.Join("|", sync.GetOptionsForPlayer(player).Select(x => x.OptionId));

    private static string State(SpiceSaveData s)
        => string.Join(",", s.Owned) + ";" + string.Join(",", s.Equipped.Select(x => x?.ToString() ?? "-")) + ";" +
           string.Join(",", s.Counters.Where(x => x.Value > 0).OrderBy(x => x.Key, StringComparer.Ordinal)
               .Select(x => x.Key + "=" + x.Value));

    private static string Digest(SpiceSaveData data) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(State(data))));

    [HarmonyPrefix]
    private static bool Prefix(RestSiteSynchronizer __instance, int __0, ref Task<bool> __result)
    {
        if (invoking) return true;
        var rm = RunManager.Instance;
        if (rm?.NetService?.Type is not (NetGameType.Host or NetGameType.Client)) return true;
        var player = rm.DebugOnlyGetState()?.GetPlayer(rm.NetService.NetId);
        if (player == null || !SpiceAccess.IsPlagueDoctor(player)) return true;
        var options = __instance.GetOptionsForPlayer(player);
        if (!options.Any(x => x is BlendRestSiteOption)) return true;
        if (pending != null || BlendSession.IsSelecting(player.NetId) || rm.RunLobby == null || __0 < 0 || __0 >= options.Count)
        {
            __result = Task.FromResult(false);
            return false;
        }
        var req = new Request();
        req.Waiting.UnionWith(rm.RunLobby.PlayerIds.Where(id => id != player.NetId));
        if (req.Waiting.Count == 0) return true;
        pending = req;
        __result = ConfirmThenChoose(__instance, player, __0, req);
        return false;
    }

    private static async Task<bool> Agree(RestSiteSynchronizer sync, Player player, Request req)
    {
        try
        {
            var data = SpiceLoadout.Snapshot(player);
            if (data == null) return false;
            var msg = new BlendRestSnapshot
            {
                Token = req.Token,
                Floor = player.RunState.TotalFloor,
                Options = Options(sync, player),
                Data = data,
                Tent = BlendRestSiteOption.HasMiniatureTent(player)
            };
            req.Expected = Digest(msg.Data);
            var key = State(data);
            for (int i = 0; i < 5 && !req.Done.Task.IsCompleted; i++)
            {
                if (pending != req || !Current(sync, player, msg.Floor)) return false;
                CustomMessageWrapper.Send(msg, RunManager.Instance.NetService);
                await Task.WhenAny(req.Done.Task, Task.Delay(900));
            }
            // 换房或开新局主动撤销的请求不属于网络超时。
            if (pending != req) return false;
            if (!req.Done.Task.IsCompletedSuccessfully || !req.Done.Task.Result ||
                !Current(sync, player, msg.Floor) || msg.Options != Options(sync, player) ||
                msg.Tent != BlendRestSiteOption.HasMiniatureTent(player) ||
                State(SpiceLoadout.Snapshot(player)!) != key ||
                RunManager.Instance.RunLobby == null || RunManager.Instance.RunLobby.PlayerIds.Any(id => id != player.NetId && !req.Confirmed.Contains(id)))
            {
                GD.PushWarning($"[spice-sync] 休息处香料状态未确认，未提交操作。floor={msg.Floor} options={msg.Options} waiting={req.Waiting.Count} 请检查各端版本并重试。");
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            GD.PushWarning("[spice-sync] 休息处同步失败 " + e.Message);
            return false;
        }
        finally { if (pending == req) pending = null; }
    }

    private static async Task<bool> ConfirmThenChoose(RestSiteSynchronizer sync, Player player, int index, Request req)
    {
        if (!await Agree(sync, player, req)) return false;
        // Call vanilla exactly once and release the bypass before its first async continuation.
        Task<bool> choice;
        invoking = true;
        try { choice = sync.ChooseLocalOption(index); }
        finally { invoking = false; }
        return await choice;
    }
    private static bool Current(RestSiteSynchronizer sync, Player player, int floor)
        => RunManager.Instance.RestSiteSynchronizer == sync && player.RunState.TotalFloor == floor
        && RunManager.Instance.DebugOnlyGetState()?.GetPlayer(player.NetId) == player
        && player.RunState.CurrentRoom is MegaCrit.Sts2.Core.Rooms.RestSiteRoom;

    internal static void Receive(ulong sender, BlendRestSnapshot msg)
    {
        try
        {
            var rm = RunManager.Instance;
            if (rm?.RunLobby == null || sender == rm.NetService.NetId || !rm.RunLobby.PlayerIds.Contains(sender)) return;
            var player = rm.DebugOnlyGetState()?.GetPlayer(sender);
            var sync = rm.RestSiteSynchronizer;
            if (player == null || !SpiceAccess.IsPlagueDoctor(player) || sync == null ||
                !Current(sync, player, msg.Floor) || msg.Token == Guid.Empty ||
                msg.Tent != BlendRestSiteOption.HasMiniatureTent(player) ||
                !sync.GetOptionsForPlayer(player).Any(x => x is BlendRestSiteOption) ||
                msg.Options != Options(sync, player)) return;

            if (Superseded.Contains((sender, msg.Token))) return;
            if (!Applied.TryGetValue(sender, out var last) || last != msg.Token)
            {
                var d = msg.Data;
                if (d.Equipped.Count < SpiceLoadout.MaxSlots || d.Equipped.Count > SpiceLoadout.EffectiveMaxSlots(player) ||
                    d.Equipped.Any(x => x != null && !d.Owned.Contains(x)) ||
                    d.Counters.GetValueOrDefault(SpiceLoadout.FreeBlendsActKey) != player.RunState.CurrentActIndex + 1 ||
                    d.Counters.GetValueOrDefault(SpiceLoadout.FreeBlendsKey) < 0) return;
                var old = SpiceLoadout.Snapshot(player);
                // 双端都没有香料时仍可休息和锻造。拒绝用空快照覆盖非空收藏。
                if (old == null || (d.Owned.Count == 0 && old.Owned.Count != 0)) return;
                if (State(old) != State(d) && !SpiceLoadout.ApplyNetworkSnapshot(player, d)) return;
                if (State(SpiceLoadout.Snapshot(player)!) != State(d))
                {
                    SpiceLoadout.ApplyNetworkSnapshot(player, old);
                    return;
                }
                if (last != Guid.Empty) Superseded.Add((sender, last));
                Applied[sender] = msg.Token;
            }
            if (State(SpiceLoadout.Snapshot(player)!) != State(msg.Data)) return;
            CustomMessageWrapper.Send(new BlendRestAck { Owner = sender, Token = msg.Token, Digest = Digest(msg.Data) }, rm.NetService);
        }
        catch (Exception e) { GD.PushWarning("[spice-sync] 接收休息处香料失败 " + e.Message); }
    }
    internal static void Confirm(ulong sender, BlendRestAck ack)
    {
        var r = pending;
        if (r == null || r.Token != ack.Token || ack.Digest != r.Expected || ack.Owner != RunManager.Instance.NetService.NetId ||
            !r.Waiting.Remove(sender)) return;
        r.Confirmed.Add(sender);
        if (r.Waiting.Count == 0) r.Done.TrySetResult(true);
    }
}

public sealed class BlendRestSnapshot : ICustomMessage
{
    public bool ShouldBroadcast => true;
    internal Guid Token;
    internal int Floor;
    internal bool Tent;
    internal string Options = "";
    internal SpiceSaveData Data = new();
    public void Serialize(PacketWriter w)
    {
        w.WriteString(Token.ToString("N"));
        w.WriteInt(Floor);
        // 保留旧包头布局，旧端会因 Options 版本标记不同拒绝混用。
        w.WriteInt(0);
        w.WriteString("");
        w.WriteBool(Tent);
        w.WriteString(Options);
        Data.Serialize(w);
    }
    public void Deserialize(PacketReader r)
    {
        Guid.TryParseExact(r.ReadString(), "N", out Token);
        Floor = r.ReadInt();
        _ = r.ReadInt();
        _ = r.ReadString();
        Tent = r.ReadBool();
        Options = r.ReadString();
        Data = new SpiceSaveData();
        Data.Deserialize(r);
    }
    public void HandleMessage(ulong senderId) => BlendRestSync.Receive(senderId, this);
}
public sealed class BlendRestAck : ICustomMessage
{
    public bool ShouldBroadcast => true;
    internal ulong Owner;
    internal string Digest = "";
    internal Guid Token;
    public void Serialize(PacketWriter w) { w.WriteULong(Owner); w.WriteString(Token.ToString("N")); w.WriteString(Digest); }
    public void Deserialize(PacketReader r) { Owner = r.ReadULong(); Guid.TryParseExact(r.ReadString(), "N", out Token); Digest = r.ReadString(); }
    public void HandleMessage(ulong senderId) => BlendRestSync.Confirm(senderId, this);
}
