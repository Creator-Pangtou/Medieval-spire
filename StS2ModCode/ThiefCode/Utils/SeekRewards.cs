using System.Collections.Generic;
using BaseLib.Patches.Saves;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Utils;

/// <summary>玩家的「寻觅」待发张数（`0` = 没有）。字段名即存档 JSON 属性名，**改名会破旧档**。</summary>
public sealed class SeekSaveData : IPacketSerializable
{
    public int Pending;

    public void Serialize(PacketWriter writer) => writer.WriteInt(Pending, 16);

    public void Deserialize(PacketReader reader) => Pending = reader.ReadInt(16);
}

/// <summary>
/// 「寻觅」的**待发账本** —— 战斗结束那一刻记下"这个玩家的卡牌奖励要多给几张"，
/// 等奖励界面真正生成时再取走（见 <see cref="Patches.SeekRewardPatch"/>）。
///
/// ## 为什么需要这么一块账本
/// 寻觅是张**能力牌**，但它要改的是**战后的卡牌奖励**。而这两件事在时间上是错开的：
/// <list type="number">
///   <item>战斗结束时 <c>Hook.AfterCombatEnd</c> 是 power **最后一个活着的窗口**
///         （之后 `Player.AfterCombatEnd()` 里 `RemoveAllPowersInternalExcept()` 会把它清掉）；</item>
///   <item>奖励界面在那之后才生成（`RewardsSet` → `CardReward.Populate`）。</item>
/// </list>
///
/// ## 存档（2026-10-22 玩家报"SL 后额外奖励消失"后补）
/// 账本**不再是纯静态字典**：走 BaseLib 的 <c>ExtendedSaveHandlers&lt;Player, SerializablePlayer&gt;</c>
/// （与「跨角色取牌冻结表」「黑雾逃离记账」同一条线：JSON 进存档、联机随 run 状态下发）。
/// 原因：战斗结束时本体紧接着就 `SaveRun`（在 `Hook.AfterCombatEnd` 之后），
/// 玩家在**奖励界面存档退出**再读档时，静态字典早没了 → 额外奖励和已经抽过的奖励对不上。
/// 现在按 `Player.NetId` 记账、随玩家存档走，读档后 `Restore` 能把它拿回来。
///
/// ## 两条纪律
///  · **写入是覆盖、不是累加**（一场战斗只有一次"结局"，重复调用只该保留最后一次的层数）；
///  · **读取即消费**（取走就删，避免奖励被反复加码 / 账本泄漏）。
/// </summary>
public static class SeekRewards
{
    /// <summary>玩家附加数据全局唯一 id（带模组前缀，防冲突）。</summary>
    public const string SaveId = "sts2mod.seekreward";

    /// <summary>NetId → 待发的额外卡牌张数。</summary>
    private static readonly Dictionary<ulong, int> Pending = [];

    // ── 注册（MainFile 调一次） ───────────────────────────────────────────────

    public static void RegisterAll()
    {
        //JSON 侧：按 public 字段名反射（int 是内建可序列化类型，无需额外 RegisterXxx）。
        ExtendedSaveTypes.RegisterObjectSaveType<SeekSaveData>(
            ExtendedSaveTypes.FieldFunc<SeekSaveData, int>(nameof(SeekSaveData.Pending)));

        //存档 + 联机：Player 附加数据（与 SpiceSaveRegistration / StealFilterSave / EscapedCombatSave 同一条线）。
        ExtendedSaveHandlers<Player, SerializablePlayer>.RegisterSave(SaveId, Snapshot, Restore);
    }

    private static SeekSaveData? Snapshot(Player player) => new() { Pending = PendingFor(player) };

    private static void Restore(Player player, SeekSaveData? data)
    {
        if (data is null) return;
        Pending[player.NetId] = data.Pending;
    }

    // ── 写 / 读 ──────────────────────────────────────────────────────────────

    /// <summary>战斗结束时登记（覆盖式）。0 或负数等同"没这回事"。</summary>
    public static void SetPending(Player player, int count)
    {
        if (count <= 0)
        {
            Pending.Remove(player.NetId);
            return;
        }

        Pending[player.NetId] = count;
    }

    /// <summary>取走该玩家的待发张数（取完即清）。没有登记过则返回 0。</summary>
    public static int Consume(Player player)
    {
        if (!Pending.TryGetValue(player.NetId, out int count)) return 0;

        Pending.Remove(player.NetId);
        return count;
    }

    /// <summary>该玩家的待发张数（0 = 没有）。</summary>
    public static int PendingFor(Player player) => Pending.TryGetValue(player.NetId, out int count) ? count : 0;

    /// <summary>新局清空（挂在开局补丁里，同 <see cref="EscapedCombatSave.Clear"/>）。</summary>
    public static void Clear() => Pending.Clear();
}
