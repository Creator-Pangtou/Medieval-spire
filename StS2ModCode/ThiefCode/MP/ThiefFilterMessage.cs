using BaseLib.Abstracts;                              // ICustomMessage / CustomMessageWrapper
using MegaCrit.Sts2.Core.Multiplayer.Serialization;   // PacketWriter / PacketReader
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.MP;

/// <summary>
/// 「允许盗贼取用哪些角色的卡牌」的**按玩家广播**：载荷 = 发送者自己的屏蔽表（逗号分隔的角色 entry，空串 = 全允许）。
///
/// 为什么要这条消息：奖励/商店/各张牌的候选清单都是**每个客户端各自算**的（本体只同步"选了哪张"，
/// 并逐步比对校验和），而"这段代码读的是本机配置"会让两端算出的候选集不同 → 分叉。
/// 于是每个人把自己的屏蔽表播出去，各客户端按**该玩家的**屏蔽表算**他的**盗贼池
/// （作者 2026-10-12 选定的口径：「两个玩家都玩盗贼时各按各的勾选」）。
/// 详见 <see cref="StealFilter"/> 的类注释。
///
/// ⚠️ **类名 + 命名空间 = 线协议类型 ID**（BaseLib 按 FullName 哈希注册，见
/// `CustomMessageWrapper.Initialize`）——**发布过之后永远不能改名/挪命名空间**，否则老版本客户端收不到。
///
/// `ShouldBroadcast = true`：先发给房主、由房主转发给其它人（非房主之间没有直连）。
/// `ShouldBuffer` 用默认的 true —— 本体只在**开局流程**中启用缓冲，正好保证"开局那条"在
/// 任何人算卡池之前落地。
/// </summary>
public sealed class ThiefFilterMessage : ICustomMessage
{
    /// <summary>发送者的屏蔽表原文（与 <c>ThiefConfig.DisabledCharacters</c> 同格式）。</summary>
    public string DisabledCharacters = "";

    public bool ShouldBroadcast => true;

    public void Serialize(PacketWriter writer) => writer.WriteString(DisabledCharacters);

    public void Deserialize(PacketReader reader) => DisabledCharacters = reader.ReadString();

    public void HandleMessage(ulong senderId) => StealFilter.SetRemote(senderId, DisabledCharacters);
}
