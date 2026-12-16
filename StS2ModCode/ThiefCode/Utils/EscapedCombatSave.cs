using System.Collections.Generic;
using System.Linq;
using BaseLib.Patches.Saves;                        // ExtendedSaveTypes / ExtendedSaveHandlers
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Serialization; // IPacketSerializable / PacketWriter / PacketReader
using MegaCrit.Sts2.Core.Runs;                      // IRunState
using MegaCrit.Sts2.Core.Saves.Runs;                // SerializablePlayer
using StS2Mod.StS2ModCode;                          // MainFile

namespace StS2Mod.ThiefCode.Utils;

/// <summary>
/// 「这一层我逃过一场战斗」的附加存档数据（玩家一份）。
/// 字段名即存档 JSON 属性名（照 <c>SpiceSaveData</c>/<see cref="StealFilterSaveData"/> 的约定：**改名会破旧档**）。
/// <c>0</c> = 本局没逃过（楼层从 1 起算，所以 0 天然是"空"）。
/// </summary>
public sealed class EscapedCombatSaveData : IPacketSerializable
{
    /// <summary>逃离那场战斗时所在的楼层（= <c>IRunState.TotalFloor</c>）；0 = 没有。</summary>
    public int EscapedFloor;

    public void Serialize(PacketWriter writer) => writer.WriteInt(EscapedFloor, 16);

    public void Deserialize(PacketReader reader) => EscapedFloor = reader.ReadInt(16);
}

/// <summary>
/// 黑雾（<see cref="Potions.BlackFog"/>）逃走的战斗**不给奖励**这件事的记账处。两条线：
///
/// ## ① 现网（本场）：<see cref="CurrentCombatEscaped"/> 这一个静态开关
/// 药水在被丢出的那一刻置位，<c>EncounterModel.ShouldGiveRewards</c> 的补丁读它——
/// 于是本体的 <c>OnCombatWon</c> 走的正是它**自己那条"无奖励"分支**
/// （<c>ProceedWithoutRewards()</c>：等 1 秒直接推进），不需要我们去伪造战斗结果、
/// 也不用去碰奖励界面的生成逻辑（详见 <see cref="Patches.EscapedCombatRewardPatch"/>）。
///
/// ## ② 存档（读档）：每人一份"逃离楼层"
/// 战斗结束时本体紧接着就 <c>SaveRun</c>（`EndCombatInternal` 里），而**重进那间"已结束"的战斗房**
/// 会走 <c>StartPreFinishedCombat</c> —— 它**再生一遍遭遇**、并再问一次
/// `Encounter.ShouldGiveRewards`：只靠内存开关（读档就没了）的话，存盘再读就能把奖励领回来 ✗。
/// 所以逃离时把楼层写进 Player 的附加存档数据（BaseLib <c>ExtendedSaveHandlers</c>，
/// 与「跨角色取牌冻结表」同一条线：JSON 进存档、联机随 run 状态下发），
/// 进战斗房的补丁再按"有没有人在这层逃过"把开关重算出来 —— 读档前后一致 ✓。
///
/// ⚠️ 楼层当"房号"：一个楼层只有一个房间（与黑手套判"还是不是那家店"同一招，
/// 见 <see cref="Relics.BlackGlove"/>），所以"同层"就是"同一场战斗"。
/// </summary>
public static class EscapedCombatSave
{
    /// <summary>玩家附加数据全局唯一 id（带模组前缀，防冲突）。</summary>
    public const string SaveId = "sts2mod.escapedcombat";

    /// <summary>NetId → 逃离楼层（0 = 没有）。</summary>
    private static readonly Dictionary<ulong, int> _floors = new();

    /// <summary>
    /// 本场战斗是不是"被黑雾逃掉的"——奖励补丁读它。
    /// 写入只有两处：药水丢出时（<see cref="MarkEscaped"/>）与进战斗房时（<see cref="RecomputeForRoom"/>）。
    /// </summary>
    public static bool CurrentCombatEscaped { get; private set; }

    // ── 注册（MainFile 调一次） ───────────────────────────────────────────────

    public static void RegisterAll()
    {
        //JSON 侧：按 public 字段名反射（int 是内建可序列化类型，无需额外 RegisterXxx）。
        ExtendedSaveTypes.RegisterObjectSaveType<EscapedCombatSaveData>(
            ExtendedSaveTypes.FieldFunc<EscapedCombatSaveData, int>(nameof(EscapedCombatSaveData.EscapedFloor)));

        //存档 + 联机：Player 附加数据（与 SpiceSaveRegistration / StealFilterSave 同一条线）。
        ExtendedSaveHandlers<Player, SerializablePlayer>.RegisterSave(SaveId, Snapshot, Restore);
    }

    private static EscapedCombatSaveData? Snapshot(Player player) => new() { EscapedFloor = FloorFor(player) };

    private static void Restore(Player player, EscapedCombatSaveData? data)
    {
        if (data is null) return;
        _floors[player.NetId] = data.EscapedFloor;
    }

    // ── 写 / 读 ──────────────────────────────────────────────────────────────

    /// <summary>黑雾逃走后调用：记下楼层并当场置位（本场奖励闸立刻生效）。</summary>
    public static void MarkEscaped(Player player, int floor)
    {
        _floors[player.NetId] = floor;
        CurrentCombatEscaped = floor > 0;
    }

    /// <summary>
    /// 进战斗房时按存档重算开关（**必须在房间逻辑之前跑**——本体在 <c>EnterInternal</c> 里
    /// 对"已结束"的房间会立刻问 `ShouldGiveRewards`，晚一步就拦不住奖励了；见补丁的注释）。
    /// 新房间自然把开关清成 false（这层没人逃过）→ 不需要额外的复位。
    /// </summary>
    public static void RecomputeForRoom(IRunState? run)
    {
        int floor = run?.TotalFloor ?? 0;
        CurrentCombatEscaped = floor > 0 && run is not null && run.Players.Any(player => FloorFor(player) == floor);
    }

    /// <summary>该玩家的逃离楼层（0 = 没有）。</summary>
    public static int FloorFor(Player player) => _floors.TryGetValue(player.NetId, out int floor) ? floor : 0;

    /// <summary>新局清空（挂在开局补丁里，同 <see cref="StealFilterSave.Clear"/>）。</summary>
    public static void Clear()
    {
        _floors.Clear();
        CurrentCombatEscaped = false;
    }
}
