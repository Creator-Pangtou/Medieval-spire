using BaseLib.Abstracts; // ICustomMessage
using MegaCrit.Sts2.Core.Multiplayer.Serialization; // PacketWriter / PacketReader

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香料全量负载同步：载荷=主人（senderId）的完整 Owned + Equipped。
/// 奖励只补收藏，消耗和转化才整量覆盖，避免旧奖励回滚新装备。
///
/// 注意：类名 + 命名空间 = 线协议类型 ID（BaseLib 按 FullName 哈希），发布后不可改名。
/// </summary>
public sealed class SpiceLoadoutMessage : ICustomMessage
{
    /// <summary>主人当前的完整负载（SpiceSaveData 已是 IPacketSerializable）。</summary>
    public SpiceSaveData Loadout = new();

    public bool ShouldBroadcast => true;

    public void Serialize(PacketWriter writer) => Loadout.Serialize(writer);

    public void Deserialize(PacketReader reader) => Loadout.Deserialize(reader);

    public void HandleMessage(ulong senderId) => SpiceLoadout.ApplyNetworkSnapshot(senderId, Loadout);
}
