using System;
using System.Collections.Generic;
using System.Linq;
using BaseLib.Abstracts; // CustomMessageWrapper（自定义消息广播）
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Context; // LocalContext（判断是否香料主人本机）
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs; // RunManager / RunState（按 NetId 找回本局玩家）

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 玩家级香料状态（收藏 + 按槽装备）。按 Player 实例弱引用存储，
/// 因此升级替换（神秘→奇异）或换遗物实例后原样保留——不存遗物实例，只存玩家。
///
/// 数据语义：
/// - Owned    = 收藏，全量（含已装香料）。卸下不消失，UI（M2）拖拽源即此列表。
/// - Equipped = 装备槽：下标=槽号、null=空槽、长度 ∈ [MaxSlots, HardMaxSlots]
///              （外部 provider 可加槽，见 <see cref="SpiceInterop"/>）；
///              低槽数型号（神秘=3）只读前 3 格。装备项都是 Owned 中项的引用。
///
/// 首次访问默认值 = 仅当该玩家确实持有香囊时种入治愈草（CreateDefault），
/// 防止非香囊角色/无香囊局也被种入并写进存档；载入存档走 Restore 整量替换，
/// 与默认值天然无冲突：有存档→存档值；无存档键→持香囊则默认值。
/// </summary>
public sealed class SpiceLoadout
{
    /// <summary>存档装备表基础定长（=当前所有香囊型号的基础最大槽数）。</summary>
    public const int MaxSlots = 4;

    /// <summary>
    /// 装备表存储硬上限（基础 4 + 外部扩展最多 8 格）。存储层**不**按当前有效槽数截断——读档时遗物可能还没恢复，
    /// 截断会永久丢装备；有效槽数只在交互提交（<see cref="ApplyEquip"/>）与 UI 中生效。
    /// </summary>
    public const int HardMaxSlots = MaxSlots + 8;

    /// <summary>收藏：全量（含已装）。</summary>
    public List<ModelId> Owned { get; } = new();

    /// <summary>装备槽（定长 MaxSlots，null=空槽）。ModelId 是引用类型（record），可空仅是注解语义。</summary>
    public List<ModelId?> Equipped { get; } = new();

    /// <summary>跨战斗计数（key = ModelId.Entry，如闪光果已参加的战斗场数）。</summary>
    public Dictionary<string, int> Counters { get; } = new();

    /// <summary>空收藏 + 定长空槽。默认种子不在此处，而在 CreateDefault()。</summary>
    public SpiceLoadout()
    {
        for (int i = 0; i < MaxSlots; i++)
            Equipped.Add(null);
    }

    /// <summary>M1 初始装载：治愈草入收藏并装槽 0（无 UI/无掉落，收藏=该默认值）。</summary>
    public static SpiceLoadout CreateDefault()
    {
        SpiceLoadout loadout = new();
        ModelId herb = ModelDb.GetId<HealingHerbSpice>();
        loadout.Owned.Add(herb);
        loadout.Equipped[0] = herb;
        return loadout;
    }

    // 预览、存档检查和回放也会 FromSerializable 出相同 NetId 的 Player。
    // 扩展存档 setter 只能写入正在反序列化的实例。NetId 只用于消息路由。
    private static readonly ConditionalWeakTable<Player, SpiceLoadout> Live = new();

    /// <summary>
    /// 玩家暂时查不到（房间切换/Player 重建窗口）时收到的网络快照。
    /// 旧实现直接丢弃，房主随后保存就写成旧负载 → 重进后药材丢失；这里先缓存，
    /// 下一次本局真实玩家 Get 时补应用。
    /// </summary>
    private static readonly Dictionary<ulong, SpiceSaveData> PendingNetwork = new();

    [System.Diagnostics.Conditional("SPICE_TRACE")]
    private static void TraceSpice(string message) => GD.Print(message);

    public static void ClearPendingSeed()
    {
        PendingNetwork.Clear();
        Live.Clear();
    }

    private static SpiceSaveData CloneSaveData(SpiceSaveData data) => new()
    {
        Owned = new List<ModelId>(data.Owned ?? []),
        Equipped = new List<ModelId?>(data.Equipped ?? []),
        Counters = data.Counters is { } counters
            ? new Dictionary<string, int>(counters)
            : new Dictionary<string, int>(),
    };

    private static SpiceLoadout CreateFor(Player player) =>
        player.Relics.OfType<ISachetModel>().Any() ? CreateDefault() : new SpiceLoadout();

    public static SpiceLoadout Get(Player player)
    {
        // 只有本局真实玩家可以领取换房期间暂存的消息，临时副本不得抢走。
        if (PendingNetwork.Count > 0 && PendingNetwork.ContainsKey(player.NetId)
            && ReferenceEquals(RunManager.Instance?.DebugOnlyGetState()?.GetPlayer(player.NetId), player)
            && PendingNetwork.Remove(player.NetId, out var pending))
        {
            ApplyIncoming(player, pending);
        }
        return Live.GetValue(player, CreateFor);
    }

    public static void Set(Player player, SpiceLoadout loadout) => Live.AddOrUpdate(player, loadout);

    /// <summary>
    /// 整量更新装备槽（调香 UI 提交/广播收端统一入口）。
    /// 规范化：长度上限 = <see cref="EffectiveMaxSlots"/>（基础 4 + 外部槽位加成）；
    /// 只保留 Owned 内的项；同种去重（保留先出现者）；
    /// Boss 香料件数上限 = <see cref="SpiceInterop.GetBossEquipCap"/>（默认 1，可被外部放宽）；
    /// 其余槽补 null。
    /// </summary>
    public static void ApplyEquip(Player player, IReadOnlyList<ModelId?>? slots)
    {
        SpiceLoadout loadout = Get(player);
        List<ModelId?> next = NormalizeSlots(loadout.Owned, slots,
            EffectiveMaxSlots(player), SpiceInterop.GetBossEquipCap(player));
        loadout.Equipped.Clear();
        loadout.Equipped.AddRange(next);
        TraceSpice($"[StS2Mod][spice-debug] ApplyEquip netId={player.NetId} hash={player.GetHashCode()} " +
                 $"owned={loadout.Owned.Count} slots={next.Count(s => s != null)}");
    }

    /// <summary>
    /// 当前玩家的有效装备长度上限 = 基础 <see cref="MaxSlots"/> + 外部槽位加成
    /// （<see cref="SpiceInterop.GetSlotBonus"/>），钳制到 <see cref="HardMaxSlots"/>。
    /// 注意：香囊实际展示槽数由 <c>SachetRelic.SlotCount</c>（基础 3/4 + 加成）决定，
    /// 这里取基础 4 只是为了给提交上来的清单一个统一上限（神秘香囊多出的格是空槽）。
    /// </summary>
    public static int EffectiveMaxSlots(Player player) =>
        Math.Min(HardMaxSlots, MaxSlots + SpiceInterop.GetSlotBonus(player));

    /// <summary>
    /// 公共规范化：去重 + 仅 Owned + Boss 件数上限 + 长度钳制。
    /// <paramref name="maxSlots"/> = 长度上限（交互提交用 <see cref="EffectiveMaxSlots"/>，
    /// 存档载入用 <see cref="HardMaxSlots"/> 且不设 Boss 上限，见 <see cref="BuildFrom"/>）；
    /// <paramref name="bossCap"/> = 允许同时装备的 Boss 药材件数。
    /// 至少补 null 到 <see cref="MaxSlots"/> 长度（保持旧存档/旧协议的定长习惯）。
    /// </summary>
    private static List<ModelId?> NormalizeSlots(List<ModelId> owned, IReadOnlyList<ModelId?>? slots,
        int maxSlots, int bossCap)
    {
        List<ModelId?> next = new();
        HashSet<ModelId> seen = new();
        int bosses = 0;
        int n = Math.Min(Math.Min(maxSlots, HardMaxSlots), slots?.Count ?? 0);
        for (int i = 0; i < n; i++)
        {
            if (slots![i] is not { } val || !owned.Contains(val) || !seen.Add(val))
            {
                next.Add(null);
                continue;
            }
            bool boss = bossCap != int.MaxValue && IsBoss(val);
            if (boss && bosses >= bossCap)
            {
                next.Add(null);
                continue;
            }
            if (boss)
                bosses++;
            next.Add(val);
        }
        while (next.Count < Math.Min(maxSlots, MaxSlots))
            next.Add(null);
        return next;
    }

    private static bool IsBoss(ModelId id) =>
        ModelDb.GetByIdOrNull<SpiceModel>(id) is { IsBossSpice: true };

    // ============ 活动药材（2026-12-03：复制右侧药材的支持） ============

    /// <summary>
    /// 一个实际生效的药材条目。
    /// GateId = 装备槽里实际占位的药材 id（复制型卸下/换位时用来校验仍生效）；
    /// EffectId/Model = 实际提供效果的药材（复制型指向右侧那一格）。
    /// SkipEquipGate = 外部贡献条目（<see cref="SpiceInterop.RegisterActiveSpiceContributor"/>）：
    /// 它本来就不在装备表里，回合效果触发前**不**做"仍在装备中"的校验。
    /// </summary>
    public readonly record struct ActiveSpice(ModelId GateId, ModelId EffectId, SpiceModel Model,
        bool SkipEquipGate = false);

    /// <summary>
    /// 解析本场战斗实际生效的药材列表。复制型（千足虫浆液）取右侧相邻一格的效果；
    /// 右侧为空、档位不支持、或右侧也是复制型时该槽不产生活动项（防递归）。
    /// </summary>
    public static List<ActiveSpice> ResolveActive(Player player, int slotCount, SachetGrade grade)
    {
        List<ActiveSpice> active = new();
        SpiceLoadout loadout = Get(player);
        for (int slot = 0; slot < slotCount && slot < loadout.Equipped.Count; slot++)
        {
            if (loadout.Equipped[slot] is not { } id)
                continue;
            if (ModelDb.GetByIdOrNull<SpiceModel>(id) is not { } spice)
                continue;
            if (!spice.AppliesToGrade(grade))
                continue;

            if (!spice.CopiesRightSlot(grade))
            {
                active.Add(new ActiveSpice(id, id, spice));
                continue;
            }

            int rightSlot = slot + 1;
            if (rightSlot >= slotCount || rightSlot >= loadout.Equipped.Count)
                continue;
            if (loadout.Equipped[rightSlot] is not { } rightId)
                continue;
            if (ModelDb.GetByIdOrNull<SpiceModel>(rightId) is not { } right)
                continue;
            if (!right.AppliesToGrade(grade) || right.CopiesRightSlot(grade))
                continue;

            active.Add(new ActiveSpice(id, rightId, right));
        }

        //外部扩展贡献（如海克斯符文「贤者之石」：收藏里未装备的药材也视为生效）。
        //贡献者必须是确定性纯函数；异常按贡献者隔离，绝不影响战斗。
        active.AddRange(SpiceInterop.CollectActiveContributions(player, slotCount, grade));
        return active;
    }

    // ============ 跨战斗计数（2026-12-03） ============

    /// <summary>免费调香次数（玩家级计数器保留键，不是药材）。</summary>
    public const string FreeBlendsKey = "__free_blends";

    /// <summary>最后一次发放免费调香次数的幕序号+1（幂等标记，防读档/重复进入重复发放）。</summary>
    public const string FreeBlendsActKey = "__free_blends_act";

    public static int GetFreeBlends(Player player) =>
        Get(player).Counters.TryGetValue(FreeBlendsKey, out int value) ? value : 0;

    /// <summary>每个阶段开始时 +1，按 CurrentActIndex 幂等；Upgraded sachet 共用玩家级数据。</summary>
    public static void GrantActFreeBlend(Player player, int actIndex)
    {
        SpiceLoadout loadout = Get(player);
        int marker = actIndex + 1; // +1 避免 act 0 的 0 被 BuildFrom 的 >0 过滤掉
        if (loadout.Counters.TryGetValue(FreeBlendsActKey, out int last) && last == marker)
            return;
        loadout.Counters[FreeBlendsActKey] = marker;
        loadout.Counters[FreeBlendsKey] = GetFreeBlends(player) + 1;
        TraceSpice($"[StS2Mod][free-blend] grant netId={player.NetId} act={actIndex} free={GetFreeBlends(player)}");
    }

    /// <summary>消耗 1 次免费调香；有微型帐篷时永不消耗。返回是否实际消耗。</summary>
    public static bool TryConsumeFreeBlend(Player player)
    {
        if (BlendRestSiteOption.HasMiniatureTent(player))
            return false;
        int count = GetFreeBlends(player);
        if (count <= 0)
            return false;
        Get(player).Counters[FreeBlendsKey] = count - 1;
        TraceSpice($"[StS2Mod][free-blend] consume netId={player.NetId} free={count - 1}");
        return true;
    }

    public static int GetCounter(Player player, ModelId id) =>
        Get(player).Counters.TryGetValue(id.Entry, out int value) ? value : 0;

    public static int IncrementCounter(Player player, ModelId id)
    {
        SpiceLoadout loadout = Get(player);
        int next = GetCounter(player, id) + 1;
        loadout.Counters[id.Entry] = next;
        return next;
    }

    public static void RemoveCounter(Player player, ModelId id) =>
        Get(player).Counters.Remove(id.Entry);

    // ============ 收藏结构变化（2026-12-03：消耗型/变化型药材） ============

    /// <summary>
    /// 从收藏与所有装备槽移除某药材（消耗型药材战后消失）。
    /// 主人本机广播全量快照；其他 peer 按确定性路径也执行同一变更。
    /// </summary>
    public static void RemoveOwned(Player player, ModelId spiceId)
    {
        SpiceLoadout loadout = Get(player);
        bool changed = loadout.Owned.Remove(spiceId);
        for (int i = 0; i < loadout.Equipped.Count; i++)
        {
            if (loadout.Equipped[i] == spiceId)
            {
                loadout.Equipped[i] = null;
                changed = true;
            }
        }
        if (changed)
        {
            loadout.Counters.Remove(spiceId.Entry);
            TraceSpice($"[StS2Mod][spice-remove] netId={player.NetId} -{spiceId.Entry} owned={loadout.Owned.Count}");
            if (LocalContext.IsMe(player))
                TryBroadcastFull(player);
        }
    }

    /// <summary>
    /// 把收藏/装备里的 oldId 原位替换为 newId（闪光果 → 闪光果核）。
    /// 主人本机广播全量快照。
    /// </summary>
    public static void ReplaceOwned(Player player, ModelId oldId, ModelId newId)
    {
        SpiceLoadout loadout = Get(player);
        bool changed = false;

        int index = loadout.Owned.IndexOf(oldId);
        if (index >= 0)
        {
            if (loadout.Owned.Contains(newId))
                loadout.Owned.RemoveAt(index);
            else
                loadout.Owned[index] = newId;
            changed = true;
        }
        else if (!loadout.Owned.Contains(newId))
        {
            loadout.Owned.Add(newId);
            changed = true;
        }

        for (int i = 0; i < loadout.Equipped.Count; i++)
        {
            if (loadout.Equipped[i] == oldId)
            {
                loadout.Equipped[i] = newId;
                changed = true;
            }
        }

        if (changed)
        {
            loadout.Counters.Remove(oldId.Entry);
            TraceSpice($"[StS2Mod][spice-transform] netId={player.NetId} {oldId.Entry} -> {newId.Entry}");
            if (LocalContext.IsMe(player))
                TryBroadcastFull(player);
        }
    }

    /// <summary>
    /// 收藏新增（去重）。掉落直入/奖励选取统一入口。
    /// 奖励消息只增加收藏，不能回滚已经提交的装备或免费次数。
    /// </summary>
    public static void AddOwned(Player player, ModelId spiceId)
    {
        SpiceLoadout loadout = Get(player);
        if (!loadout.Owned.Contains(spiceId))
        {
            loadout.Owned.Add(spiceId);
            TraceSpice($"[StS2Mod][spice-add] netId={player.NetId} +{spiceId.Entry} owned={loadout.Owned.Count}");

            // 只有香料主人自己的客户端是权威。奖励 OnSelect 在部分 peer 上也会替远端玩家执行，
            // 那些端的本地 AddOwned 只是临时状态，不能反向广播（否则会出现"谁先跑谁算数"的分叉）。
            if (LocalContext.IsMe(player))
                TryBroadcastFull(player, reward: true);
        }
    }

    private const string RewardMarker = "__spice_reward";

    /// <summary>
    /// 把主人当前的全量负载广播给其他 peer（房主据此更新存档/联机 run 状态里的副本）。
    /// 广播失败只记日志、绝不影响本地状态。
    /// </summary>
    private static void TryBroadcastFull(Player player, bool reward = false)
    {
        try
        {
            SpiceSaveData snapshot = Snapshot(player)!;
            if (reward) snapshot.Counters[RewardMarker] = 1;
            CustomMessageWrapper.Send(new SpiceLoadoutMessage { Loadout = snapshot });
            TraceSpice($"[StS2Mod][spice-sync] broadcast netId={player.NetId} owned={snapshot.Owned.Count} " +
                     $"equipped={snapshot.Equipped.Count(e => e != null)}");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 香料同步广播失败（本机仍生效；远端这一局可能不同步）: {e.Message}");
        }
    }

    /// <summary>当前装备里是否已有任意 Boss 香料（UI 拦截第二件用）。</summary>
    public static bool HasBossEquipped(Player player)
    {
        SpiceLoadout loadout = Get(player);
        return loadout.Equipped.Any(e => e is { } v && IsBoss(v));
    }

    /// <summary>ExtendedSave getter：在 SerializablePlayer 快照（存档/联机）时被调用，拍数据副本。</summary>
    public static SpiceSaveData? Snapshot(Player player)
    {
        SpiceLoadout loadout = Get(player);
        return new SpiceSaveData
        {
            Owned = loadout.Owned.ToList(),
            Equipped = loadout.Equipped.ToList(),
            Counters = new Dictionary<string, int>(loadout.Counters),
        };
    }

    /// <summary>
    /// ExtendedSave setter 只还原传入的对象，不影响同一账号当前正在玩的角色。
    /// </summary>
    public static void Restore(Player player, SpiceSaveData? data)
    {
        if (data == null) Live.Remove(player);
        else Set(player, BuildFrom(data));
    }

    internal static void ApplyIncoming(Player player, SpiceSaveData data)
    {
        if (!data.Counters.ContainsKey(RewardMarker))
        {
            ApplyNetworkSnapshot(player, data);
            return;
        }

        // 奖励可重复送达。补齐缺少的收藏，保留当前玩家的装备、计数和原有顺序。
        var live = Get(player);
        foreach (var id in data.Owned)
            if (!live.Owned.Contains(id) && ModelDb.GetByIdOrNull<SpiceModel>(id) != null)
                live.Owned.Add(id);
    }

    /// <summary>
    /// 网络收端：按 NetId 找回本局玩家并整量应用主人发来的全量负载。
    /// 消息处理链绝不能抛——外层 try/catch 兜底。
    /// </summary>
    public static void ApplyNetworkSnapshot(ulong netId, SpiceSaveData? data)
    {
        if (data == null)
            return;
        if (LocalContext.NetId is { } me && me == netId)
            return; // 不该有回环；真来了也不覆盖本机（本机才是权威）

        try
        {
            RunState? state = RunManager.Instance?.State;
            Player? player = state?.GetPlayer(netId);
            if (player == null)
            {
                // 房间切换/Player 重建窗口：不能丢，缓存到下一次本局玩家 Get 再应用。
                PendingNetwork[netId] = CloneSaveData(data);
                GD.PushWarning($"[StS2Mod][spice-sync] queued (player not found) netId={netId} " +
                               $"owned={data.Owned?.Count}");
                return;
            }
            // 先应用同一玩家在换房窗口错过的消息，再处理刚到的奖励。
            if (PendingNetwork.ContainsKey(netId)) Get(player);
            ApplyIncoming(player, data);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 香料同步应用失败 netId={netId}: {e.Message}");
        }
    }

    /// <summary>
    /// 网络收端（已有 Player 引用时）：用发送方（=主人）的 Owned/Equipped 整量替换本地负载。
    /// 只对已定位的玩家实例生效。清理该玩家的更早待处理消息。
    /// </summary>
    public static bool ApplyNetworkSnapshot(Player player, SpiceSaveData? data)
    {
        if (data == null)
            return false;

        try
        {
            SpiceLoadout loadout = BuildFrom(data);
            Set(player, loadout);
            PendingNetwork.Remove(player.NetId);
            TraceSpice($"[StS2Mod][spice-sync] apply netId={player.NetId} owned={loadout.Owned.Count} " +
                     $"equipped={loadout.Equipped.Count(e => e != null)}");
            return true;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 香料同步应用失败 netId={player.NetId}: {e}");
            return false;
        }
    }

    /// <summary>从存档载荷构建规范化负载（与 Restore 同规则）。</summary>
    private static SpiceLoadout BuildFrom(SpiceSaveData data)
    {
        List<ModelId> owned = new();
        HashSet<ModelId> seen = new();
        if (data.Owned != null)
        {
            foreach (ModelId id in data.Owned)
            {
                if (id != null && seen.Add(id))
                    owned.Add(id);
            }
        }

        // 读档迁移兜底：旧版房主的 Owned 可能没跟上，但装备槽里仍留着香料 id。
        // 槽位中出现的合法 id 视为已拥有；否则 NormalizeSlots 会把它们全部丢掉。
        if (data.Equipped != null)
        {
            foreach (ModelId? id in data.Equipped)
            {
                if (id != null && seen.Add(id))
                    owned.Add(id);
            }
        }

        SpiceLoadout loadout = new();
        loadout.Owned.AddRange(owned);
        //存储规范化只用硬上限、不设 Boss 上限：读档时遗物/外部 provider 可能尚未恢复，
        //按"当前有效"截断会把额外槽里的装备永久丢掉（2026-12-10 扩展接口）。
        List<ModelId?> eq = NormalizeSlots(owned, data.Equipped, HardMaxSlots, int.MaxValue);
        loadout.Equipped.Clear();
        loadout.Equipped.AddRange(eq);

        if (data.Counters != null)
        {
            foreach (KeyValuePair<string, int> pair in data.Counters)
            {
                if (!string.IsNullOrEmpty(pair.Key) && pair.Value > 0)
                    loadout.Counters[pair.Key] = pair.Value;
            }
        }
        return loadout;
    }
}
