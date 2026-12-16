using System.Collections.Generic;
using BaseLib.Patches.Saves;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace StS2Mod.PaladinCode.Utils;

/// <summary>玩家「找寻方向」待发遗物数量（0 = 没有）。字段名即存档 JSON 属性名。</summary>
public sealed class SeekDirectionSaveData : IPacketSerializable
{
    public int Pending;

    public void Serialize(PacketWriter writer) => writer.WriteInt(Pending, 16);

    public void Deserialize(PacketReader reader) => Pending = reader.ReadInt(16);
}

/// <summary>
/// 「找寻方向」的待发遗物账本：完成 3 个 ? 房间后卡牌从牌组移除，
/// 但遗物要到下一场战斗结束才发，所以必须用玩家附加存档把状态带过房间/存档/联机。
///
/// 形制照主树 <c>SeekRewards</c>：按 <see cref="Player.NetId"/> 记 int，
/// 写入覆盖、读取消费；JSON 进存档、联机随 run 状态下发。
/// </summary>
public static class SeekDirectionRewards
{
    public const string SaveId = "sts2mod.paladin.seekdirection";

    private static readonly Dictionary<ulong, int> Pending = [];

    public static void RegisterAll()
    {
        ExtendedSaveTypes.RegisterObjectSaveType<SeekDirectionSaveData>(
            ExtendedSaveTypes.FieldFunc<SeekDirectionSaveData, int>(nameof(SeekDirectionSaveData.Pending)));

        ExtendedSaveHandlers<Player, SerializablePlayer>.RegisterSave(SaveId, Snapshot, Restore);
    }

    private static SeekDirectionSaveData? Snapshot(Player player) => new() { Pending = PendingFor(player) };

    private static void Restore(Player player, SeekDirectionSaveData? data)
    {
        if (data is null) return;
        Pending[player.NetId] = data.Pending;
    }

    public static void AddPending(Player player, int count)
    {
        if (count <= 0) return;
        Pending[player.NetId] = PendingFor(player) + count;
    }

    public static int Consume(Player player)
    {
        if (!Pending.TryGetValue(player.NetId, out int count)) return 0;
        Pending.Remove(player.NetId);
        return count;
    }

    public static int PendingFor(Player player)
        => Pending.TryGetValue(player.NetId, out int count) ? count : 0;

    public static void Clear() => Pending.Clear();
}
