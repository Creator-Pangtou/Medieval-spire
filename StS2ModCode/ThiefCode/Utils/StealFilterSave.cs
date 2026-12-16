using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;   // IPacketSerializable / PacketWriter / PacketReader
using MegaCrit.Sts2.Core.Runs;                          // RunState
using BaseLib.Patches.Saves;                            // ExtendedSaveTypes / ExtendedSaveHandlers
using MegaCrit.Sts2.Core.Saves.Runs;                    // SerializablePlayer
using StS2Mod.StS2ModCode;                          // MainFile
using MegaCrit.Sts2.Core.Context;                      // LocalContext
using StS2Mod.ThiefCode.Config;                        // ThiefConfig

namespace StS2Mod.ThiefCode.Utils;

/// <summary>
/// 「允许盗贼取用哪些角色的卡牌」的**本局冻结表**——进 run 同步状态的那一份。
///
/// ## 为什么必须走这里（2026-10-12 的多人分叉事故）
/// 跨池注入（<see cref="StS2Mod.ThiefCode.Testing.CrossPoolInjection"/>）会改变**卡池内容**，
/// 而卡池是每个客户端各自算的（本体只同步"选了哪张"再比对校验和）。所以只要两端的屏蔽表
/// 有一丝不同，"随机造牌"类效果（白噪声 / 攻击药水 / 即兴表演 / 烟雾弹…）就会分叉。
/// 旧方案有两处硬伤：
///   ① 本机玩家读**本地配置**、对端读**异步广播**（没到就是 null，还会落到"并集"兜底）；
///   ② 广播是**懒发**的（第一次查池子才发）——等消息到，游戏早就在算候选集了。
/// 结果：玩家日志里同一局 7 次 `State divergence`，全部落在"随机造牌"上（v3.0.0 实测）。
///
/// 现在改成**冻结表**：
///   · 开局广播提前到大楼的**缓冲窗口内**（`RunManager.InitializeNewRun`，
///     本体在这里 `SetBufferMessages(true)`，直到 `RunStarted` 前才释放）→ **开局前必达**；
///   · `RunStarted` 时把"每人一份"的结果**冻进 <see cref="Player"/> 的附加存档数据**
///     （BaseLib `ExtendedSaveHandlers<Player, SerializablePlayer>`，与香料同一条线：
///     JSON 进存档、联机随 run 状态下发）→ 之后**本局内永不改变**；
///   · run 中的一切读法只看冻结表（连 owner 未知时的兜底并集也是从冻结表算的）→
///     两端任意时刻结果逐字节相同 ✓。
///
/// ## 与"配置改了立刻生效"的关系
/// 冻结 = 本局内不再受配置变化影响（改勾选从**下一局**开始生效）。这是刻意的：
/// 局中改设置若即时生效，就又会因为"两端何时收到"而分叉。
///
/// ## 字段/类型约束（照 <c>Spices/SpiceSaveData</c> 的踩坑记录）
/// public 无参构造 + <see cref="IPacketSerializable"/>；字段名即存档 JSON 属性名，**改名会破旧档**。
/// </summary>
public sealed class StealFilterSaveData : IPacketSerializable
{
    /// <summary>该玩家的屏蔽表原文（逗号分隔的角色 entry；空串 = 全允许）。</summary>
    public string DisabledCharacters = "";

    public void Serialize(PacketWriter writer) => writer.WriteString(DisabledCharacters ?? "");

    public void Deserialize(PacketReader reader) => DisabledCharacters = reader.ReadString();
}

/// <summary>
/// 冻结表的持有与存取。注册一次（<c>MainFile</c>），之后：
/// <see cref="Bake"/> 冻结本局 → <see cref="EntriesFor"/> / <see cref="UnionEntries"/> 只读冻结值。
/// </summary>
public static class StealFilterSave
{
    /// <summary>玩家附加数据全局唯一 id（含模组名前缀，防冲突）。</summary>
    public const string SaveId = "sts2mod.stealfilter";

    /// <summary>NetId → 屏蔽表原文（本局冻结）。</summary>
    private static readonly Dictionary<ulong, string> _frozen = new();

    /// <summary>冻结表的并集缓存（Bake/Clear/Restore 时失效）。</summary>
    private static HashSet<string>? _union;

    /// <summary>本局的冻结是否已经做过（做了之后不再被 <see cref="Bake"/> 之外的任何东西改动）。</summary>
    public static bool IsBaked { get; private set; }

    // ── 注册（MainFile 调一次） ───────────────────────────────────────────────

    public static void RegisterAll()
    {
        // JSON 侧：按 public 字段名反射（string 是内建可序列化类型，无需额外 RegisterXxx）。
        ExtendedSaveTypes.RegisterObjectSaveType<StealFilterSaveData>(
            ExtendedSaveTypes.FieldFunc<StealFilterSaveData, string>(nameof(StealFilterSaveData.DisabledCharacters)));

        // 存档 + 联机：Player 附加数据（与 SpiceSaveRegistration 同一条线）。
        ExtendedSaveHandlers<Player, SerializablePlayer>.RegisterSave(SaveId, Snapshot, Restore);

        //⚠️ **必须在初始化时就订阅 RunStarted**（2026-10-19 玩家报「屏蔽表完全不生效」的根因）：
        //   这个事件每局只发一次。以前订阅挂在 CrossPoolInjection.Extras() 里（懒订阅）——
        //   第一次查卡池最早也发生在 RunStarted **之后**，于是**本次进程的第一局**永远收不到事件、
        //   Bake 从不执行、_frozen 为空 → 屏蔽判据落到空并集 → 勾选形同不存在。
        //   第二局才"恰好"正常（订阅已在上局挂上）—— 极容易漏测。
        EnsureRunStartedSubscription();
    }

    /// <summary>本局 run 的最新引用（RunStarted 时记录；给"测试"模块的兜底查 seed 用）。</summary>
    public static RunState? StashedRun { get; private set; }

    private static bool _runStartedSubscribed;

    /// <summary>订阅 <see cref="RunManager.RunStarted"/>（幂等；必须在模组初始化时调用，见 <see cref="RegisterAll"/>）。</summary>
    private static void EnsureRunStartedSubscription()
    {
        if (_runStartedSubscribed) return;
        _runStartedSubscribed = true;

        try
        {
            RunManager.Instance.RunStarted += OnRunStarted;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 跨角色取牌：RunStarted 订阅失败: {e.Message}");
        }
    }

    private static void OnRunStarted(RunState run)
    {
        StashedRun = run;

        try
        {
            //把"每人一份的屏蔽表"**冻结**进本局（随 run 状态同步 → 两端一致、局中不变）。
            //此时开局广播已随缓冲释放处理完（本体的释放点就在 RunStarted 之前一行）✓。
            //清上一局与广播都在 InitializeNewRun 的补丁里做（必须在缓冲窗口内发出去）。
            //若已经 Bake 过（读档/中途加入时走 ExtendedSave 的 Restore），就不再覆盖 ✓。
            if (!IsBaked) Bake(run);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 跨角色取牌屏蔽表开局冻结失败: {e.Message}");
        }
    }

    /// <summary>ExtendedSave getter：存档/下发给他人时取"本局冻结值"。</summary>
    private static StealFilterSaveData? Snapshot(Player player)
        => new() { DisabledCharacters = RawFor(player) ?? "" };

    /// <summary>
    /// ExtendedSave setter：载入存档 / 收到房主下发的 run 状态时整量覆盖。
    /// 一旦收到过（说明本局状态来自权威方），就标记为"已冻结"，防止随后被本地 <see cref="Bake"/> 覆写。
    /// </summary>
    private static void Restore(Player player, StealFilterSaveData? data)
    {
        if (data is null) return;
        _frozen[player.NetId] = data.DisabledCharacters ?? "";
        _union = null;
        IsBaked = true;
        MainFile.Logger.Info($"[{MainFile.ModId}] 跨角色取牌：载入玩家 {player.NetId} 的屏蔽表「{Fmt(_frozen[player.NetId])}」");
    }

    // ── 冻结 / 读取 ──────────────────────────────────────────────────────────

    /// <summary>
    /// 冻结本局：本机玩家取本地配置，其他人取广播来的原文（缓冲窗口保证此时已到齐；缺了就按"全允许"并告警，
    /// 两端仍然一致——因为两边看到的都是"没收到"）。
    /// </summary>
    public static void Bake(RunState run)
    {
        _frozen.Clear();
        _union = null;
        ulong? me = LocalContext.NetId;

        foreach (Player player in run.Players)
        {
            string raw;
            if (me is { } myId && player.NetId == myId)
            {
                raw = ThiefConfig.DisabledCharacters ?? "";
            }
            else if (StealFilter.TryGetRemoteRaw(player.NetId, out string? remote))
            {
                raw = remote ?? "";
            }
            else
            {
                raw = "";
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] 跨角色取牌：开局广播里没有玩家 {player.NetId} 的屏蔽表，本局按「全允许」冻结");
            }

            _frozen[player.NetId] = raw;
        }

        IsBaked = true;
        MainFile.Logger.Info(
            $"[{MainFile.ModId}] 跨角色取牌：本局冻结表 = " +
            string.Join("；", _frozen.Select(kv => $"{kv.Key}:{Fmt(kv.Value)}")));
    }

    /// <summary>本局该玩家的屏蔽表原文；没有（run 外/未冻结/查无此人）返回 null。</summary>
    public static string? RawFor(Player? player)
        => player is not null && _frozen.TryGetValue(player.NetId, out string? raw) ? raw : null;

    /// <summary>本局该玩家解析后的屏蔽表；null = 无从判断（<see cref="StealFilter.IsPoolBlocked"/> 会落到并集）。</summary>
    public static IReadOnlySet<string>? EntriesFor(Player? player)
        => RawFor(player) is { } raw ? StealFilter.ParseRaw(raw) : null;

    /// <summary>冻结表的并集（owner 未知时的确定性兜底：宁可少给，绝不两端不同）。Bake/Clear 时重算。</summary>
    public static HashSet<string> UnionEntries() => _union ??= ComputeUnion();

    private static HashSet<string> ComputeUnion()
    {
        HashSet<string> union = new(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in _frozen.Values) union.UnionWith(StealFilter.ParseRaw(raw));
        return union;
    }

    /// <summary>新局 / 离开 run：清空冻结（下一局重新 Bake）。</summary>
    public static void Clear()
    {
        _frozen.Clear();
        _union = null;
        IsBaked = false;
    }

    private static string Fmt(string? raw)
        => string.IsNullOrEmpty(raw) ? "（空 = 全允许）" : raw;
}
