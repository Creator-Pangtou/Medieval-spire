using System;
using System.Collections.Generic;
using System.Linq;
using BaseLib.Config;
using StS2Mod.StS2ModCode;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using StS2Mod.ThiefCode.Config;
using StS2Mod.ThiefCode.MP;

namespace StS2Mod.ThiefCode.Utils;

/// <summary>
/// **「哪些角色的卡牌允许被盗贼取用」的运行时真相来源**（模组配置 + 多人同步）。
///
/// 作者 2026-10-12 定的口径：玩家可以在 BaseLib 的模组配置里逐个角色勾选，取消勾选的角色，
/// 其卡牌**不再出现在盗贼的任何跨颜色来源里**（开局偷池 / 手法 / 千面 / 随机应变 / 复用 /
/// 偷梁换柱 / 顺手牵羊 / 一掷千金 / 豪赌 / 闪身 / 模仿大师 / 寻觅 …）。
/// 默认**全勾**（= 与没有这个设置时完全一致），配置里只存**被屏蔽**的角色（空串 = 全允许）。
///
/// ## 为什么"设置"必须同步（而不是各人读本机配置就完事）
/// 奖励选项、商店货、各张牌的候选清单都是**每个客户端各自算**的（本体只在选完之后同步选择结果，
/// 并逐步比对校验和；见 `ChecksumTracker` / `PlayerChoiceSynchronizer` 的注释）。
/// 所以只要"同一个玩家的候选集"在两端不同，就会分叉。而"两端 mod 集合不同"这条路引擎已经堵死
/// （`JoinFlow` 比对 `ModManager.GetGameplayRelevantModNameList()`，不等直接拒绝连接）——
/// 于是**本机配置是唯一新引入的分叉源**，把它同步掉就干净了。
///
/// ## 同步协议（**按玩家**，不是"全队一份"）—— 2026-10-12 二次改版：冻结表
///  · **本局只认冻结表**（<see cref="StealFilterSave"/>）：`RunStarted` 时把每人一份的结果
///    冻进 Player 的附加存档数据（随 run 状态下发），局中不再改变；<see cref="EntriesOf"/> 只读它。
///    → 两端任意时刻逐字节相同（这是多人 lockstep 的硬要求）。
///  · 冻结的输入：本机玩家 = 本地配置；其他人 = <see cref="ThiefFilterMessage"/> 广播来的原文。
///    广播点在 **`RunManager.InitializeNewRun`**（本体此时已 `SetBufferMessages(true)`，
///    到 `RunStarted` 前才释放）→ **开局前必达**，且两端在同一条同步序列里处理 → 确定性 ✓。
///    （旧版是懒发——第一次查池子才发，消息到得比候选集计算还晚，这才是 10-12 分叉事故的根。）
///  · 改配置：**从下一局开始生效**（局中冻结不动，避免"谁先收到"再次引入分叉）。
///  · 单机：`CustomMessageWrapper.Send` 落到本体的空 NetService，是空操作，不报错。
///
/// ## 归属玩家怎么找
/// 卡池查询是按玩家发起的，但 `CardPoolModel.GetUnlockedCards` 只拿到 `UnlockState`。
/// 用**引用相等**在 `RunState.Players` 里反查（`p.UnlockState`）；查不到（`RunState.UnlockState`
/// 是 `new UnlockState(players.Select(...))` 拼出来的合并实例、`UnlockState.all`、预热路径）
/// → 返回 null，此时<see cref="IsPoolBlocked"/> 回退到**全体并集**（确定性 + 保守：宁可少给）。
/// </summary>
public static class StealFilter
{
    /// <summary>屏蔽表发生变化（本机改设置 / 收到远端广播）时触发 —— 跨池注入据此让本局的抽取缓存失效。</summary>
    public static event Action? Changed;

    private static readonly Dictionary<ulong, HashSet<string>> _remote = new();

    /// <summary>远端屏蔽表的**原文**——<see cref="StealFilterSave.Bake"/> 冻结时要用原文（_remote 只是解析后的视图）。</summary>
    private static readonly Dictionary<ulong, string> _remoteRaw = new();

    private static string? _localRawCache;
    private static HashSet<string> _local = [];
    private static Dictionary<CardPoolModel, string>? _poolToEntry;

    // ── 本机屏蔽表 ────────────────────────────────────────────────────────────

    /// <summary>本机配置里的屏蔽表（解析后；配置串变了自动重建）。</summary>
    public static IReadOnlySet<string> LocalEntries
    {
        get
        {
            string raw = ThiefConfig.DisabledCharacters ?? "";
            if (!string.Equals(raw, _localRawCache, StringComparison.Ordinal))
            {
                _localRawCache = raw;
                _local = ParseRaw(raw);
            }

            return _local;
        }
    }

    /// <summary>勾选框改本机屏蔽表：<paramref name="allowed"/>=true 表示"允许该角色被偷"。</summary>
    public static void SetLocalEntryAllowed(string entry, bool allowed)
    {
        var next = new HashSet<string>(LocalEntries, StringComparer.OrdinalIgnoreCase);
        if (allowed)
        {
            next.Remove(entry);
        }
        else
        {
            next.Add(entry);
        }

        //排序写回：同一组勾选永远产出同一个串（多人比对日志时好读，落盘也稳定）。
        ThiefConfig.DisabledCharacters = string.Join(",", next.OrderBy(e => e, StringComparer.Ordinal));

        //BaseLib 在退出设置界面/关游戏时会整体保存；这里补一次去抖保存纯属保险。
        if (ModConfigRegistry.Get<ThiefConfig>() is not { } config) return;

        config.SaveDebounced();
        config.Changed();
        config.ConfigReloaded();   //同页其它行 / 其它界面刷新（也会回调 NotifyConfigChanged）
    }

    // ── 远端屏蔽表 ────────────────────────────────────────────────────────────

    /// <summary>消息收端：记下 <paramref name="senderId"/> 这位玩家的屏蔽表。</summary>
    public static void SetRemote(ulong senderId, string? raw)
    {
        raw ??= "";
        if (LocalContext.NetId is { } me && senderId == me) return;   //不该有回环；真来了也不覆盖自己

        HashSet<string> set = ParseRaw(raw);
        if (_remote.TryGetValue(senderId, out HashSet<string>? old) && old.SetEquals(set)) return;

        _remote[senderId] = set;
        _remoteRaw[senderId] = raw;
        MainFile.Logger.Info(
            $"[{MainFile.ModId}] 跨角色取牌：收到玩家 {senderId} 的屏蔽表「{(raw.Length == 0 ? "（空 = 全允许）" : raw)}」");
        Changed?.Invoke();
    }

    /// <summary>远端屏蔽表原文（<see cref="StealFilterSave.Bake"/> 冻结用）。没收到过返回 false。</summary>
    public static bool TryGetRemoteRaw(ulong netId, out string? raw) => _remoteRaw.TryGetValue(netId, out raw);


    /// <summary>把我的屏蔽表广播出去。单机为安全空操作；run 不存在时直接返回。</summary>
    public static void BroadcastMine()
    {
        if (TryGetRunState() is null) return;
        BroadcastMineLoose();
    }

    /// <summary>
    /// 宽松版：**不要求 run 已就绪** —— 专供开局缓冲窗口（<c>InitializeNewRun</c>）里调用，
    /// 那时 <c>RunManager.State</c> 可能还没赋值；单机仍落到空 NetService，是空操作。
    /// </summary>
    public static void BroadcastMineLoose()
    {
        try
        {
            CustomMessageWrapper.Send(
                new ThiefFilterMessage { DisabledCharacters = ThiefConfig.DisabledCharacters ?? "" });
        }
        catch (Exception e)
        {
            //同步失败绝不能拖垮游戏：本机仍按自己的设置跑，只是别人那边可能算得不一样。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 跨角色取牌屏蔽表广播失败: {e.Message}");
        }
    }

    /// <summary>
    /// 拿当前 RunState；**没有 run / 拿到就抛**都返回 null。
    /// `RunManager.Instance.State` 是 private 字段（靠 Publicizer 可见），非 run 期间取它可能抛 ——
    /// 本文件里每一处访问都走这里，免得在出牌/奖励链路上冒出异常（那条链路一出错就是卡死）。
    /// </summary>
    private static RunState? TryGetRunState()
    {
        try
        {
            return RunManager.Instance?.State;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>新一局开始：忘掉上一局的远端屏蔽表，并重播自己那份。</summary>
    public static void ResetForRun()
    {
        //开局先播默认屏蔽表（只播一次；第三方角色默认不勾选）——必须在 Bake 读配置之前。
        ThiefConfig.EnsureDefaultBlocklist();

        _remote.Clear();
        _remoteRaw.Clear();
        Changed?.Invoke();
    }

    /// <summary>配置变更钩子（<see cref="ThiefConfig"/> 的 <c>OnConfigReloaded</c>）：局中重播（**本局冻结表不受影响，下一局才生效**）。</summary>
    public static void NotifyConfigChanged()
    {
        Changed?.Invoke();

        if (TryGetRunState() is not null) BroadcastMine();
    }

    // ── 判据 ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// 这位玩家的屏蔽表 —— **只读本局冻结表**（<see cref="StealFilterSave"/>）。
    /// 绝不再读本地配置 / 远端消息：那两个都是"各端各时刻不同"的分叉源（2026-10-12 事故），
    /// 冻结表是随 run 状态同步的，两端任意时刻逐字节相同。null = 该玩家不在冻结表里。
    /// </summary>
    public static IReadOnlySet<string>? EntriesOf(Player? owner) => StealFilterSave.EntriesFor(owner);

    /// <summary>这个卡池所属的角色是否被（<paramref name="owner"/> 视角下）屏蔽。</summary>
    public static bool IsPoolBlocked(CardPoolModel? pool, Player? owner)
    {
        if (pool is null || !PoolToEntry.TryGetValue(pool, out string? entry)) return false;   //无色/共享池：不屏蔽

        IReadOnlySet<string> set = EntriesOf(owner) ?? UnionEntries();
        return set.Count > 0 && set.Contains(entry);
    }

    /// <summary>这张牌所属的角色是否被（<paramref name="owner"/> 视角下）屏蔽。</summary>
    public static bool IsCardBlocked(CardModel? card, Player? owner) => IsPoolBlocked(card?.Pool, owner);

    /// <summary>把 <c>GetUnlockedCards</c> 的 UnlockState 反查回"这个池是为谁查的"（引用相等）。</summary>
    public static Player? ResolveOwner(UnlockState? unlockState)
    {
        if (unlockState is null) return null;

        try
        {
            if (TryGetRunState() is not { } state) return null;

            foreach (Player player in state.Players)
            {
                if (ReferenceEquals(player.UnlockState, unlockState)) return player;
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 跨角色取牌：归属玩家解析失败（按并集处理）: {e.Message}");
        }

        return null;
    }

    // ── 内部 ─────────────────────────────────────────────────────────────────

    /// <summary>角色池 → 角色 entry。共享池（无色/诅咒/事件…）不在表里 = 永远不屏蔽。</summary>
    private static Dictionary<CardPoolModel, string> PoolToEntry =>
        _poolToEntry ??= ModelDb.AllCharacters
            .GroupBy(c => c.CardPool)
            .ToDictionary(g => g.Key, g => g.First().Id.Entry);

    /// <summary>
    /// 全体冻结表的并集（"归属玩家未知"时的保守回退）——同样只来自冻结表，
    /// 所以两端一致（**旧版是"本地配置 ∪ 已到达的远端表"，正是分叉源之一**）。
    /// </summary>
    private static HashSet<string> UnionEntries() => StealFilterSave.UnionEntries();

    /// <summary>解析逗号分隔的屏蔽表。比较器统一 OrdinalIgnoreCase（entry 大小写不该影响判据）。</summary>
    public static HashSet<string> ParseRaw(string? raw)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(raw)) return set;

        foreach (string entry in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            set.Add(entry);
        }

        return set;
    }
}
