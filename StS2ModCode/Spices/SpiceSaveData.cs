using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization; // IPacketSerializable / PacketWriter / PacketReader 及扩展方法

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 存档/联机同步的纯数据载体。要求（ExtendedSaveHandlers.RegisterSave 3 参重载已核实）：
/// - public 无参构造；
/// - 实现 IPacketSerializable：Serialize(PacketWriter) / Deserialize(PacketReader)；
/// - JSON 侧由 ExtendedSaveTypes.FieldFunc 按 public 字段名反射 —— 字段名即存档 JSON 属性名，
///   改名会破坏旧存档，保持稳定。
/// </summary>
public sealed class SpiceSaveData : IPacketSerializable
{
    /// <summary>收藏（全量，含已装）。</summary>
    public List<ModelId> Owned = new();

    /// <summary>装备槽，最多 SpiceLoadout.HardMaxSlots，null=空槽。（ModelId 为引用类型，可空仅是注解。）</summary>
    public List<ModelId?> Equipped = new();

    /// <summary>
    /// 跨战斗计数（key = ModelId.Entry，如闪光果的已战斗场数）。
    /// 字段名即存档 JSON 属性名，发布后不可改；旧存档缺该字段时保留初始空表。
    /// </summary>
    public Dictionary<string, int> Counters = new();

    public void Serialize(PacketWriter writer)
    {
        // 收藏：整表直写
        writer.WriteFullModelIdList(Owned);

        // 装备槽：先写数量，再逐项 "null 标记 + 全 id"（可空单项先 WriteBool 再 WriteFullModelId）
        writer.WriteInt(Equipped.Count);
        foreach (ModelId? id in Equipped)
        {
            writer.WriteBool(id != null);
            if (id != null)
                writer.WriteFullModelId(id);
        }

        // 计数：放在最后（同版本新增字段；联机双方需同版本）
        writer.WriteInt(Counters.Count);
        foreach (KeyValuePair<string, int> pair in Counters)
        {
            writer.WriteString(pair.Key);
            writer.WriteInt(pair.Value);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        // ⚠️ 网络载荷是位置协议：与旧版本/其他实现错位时，count 会被读成垃圾。
        // 这里对每个数量做上限防御，宁可丢掉这条同步，也不能按天文数字分配/读取导致崩溃。
        const int MaxOwned = 512;

        int ownedCount = reader.ReadInt();
        if (ownedCount < 0 || ownedCount > MaxOwned)
        {
            GD.PushWarning($"[StS2Mod][spice-sync] 非法收藏数量 {ownedCount}，丢弃本条快照");
            Owned = new List<ModelId>();
            Equipped = new List<ModelId?>();
            Counters = new Dictionary<string, int>();
            return;
        }

        Owned = new List<ModelId>(ownedCount);
        HashSet<ModelId> seen = new();
        for (int i = 0; i < ownedCount; i++)
        {
            ModelId? id = reader.ReadFullModelId();
            if (id != null && seen.Add(id))
                Owned.Add(id);
        }

        // 按写入的原样数量读满（保证流对齐），只保留前 HardMaxSlots 个；多余由 Restore 规范化。
        int count = reader.ReadInt();
        if (count < 0 || count > 256)
        {
            GD.PushWarning($"[StS2Mod][spice-sync] 非法装备数量 {count}，丢弃本条快照");
            Owned = new List<ModelId>();
            Equipped = new List<ModelId?>();
            Counters = new Dictionary<string, int>();
            return;
        }
        List<ModelId?> equipped = new();
        for (int i = 0; i < count; i++)
        {
            bool has = reader.ReadBool();
            ModelId? id = has ? reader.ReadFullModelId() : null;
            if (i < SpiceLoadout.HardMaxSlots)
                equipped.Add(id);
        }
        Equipped = equipped;

        // 计数：数量做上限防御（脏包/旧协议不炸），逐项读回。
        int counterCount = Math.Clamp(reader.ReadInt(), 0, 256);
        Dictionary<string, int> counters = new();
        for (int i = 0; i < counterCount; i++)
        {
            string key = reader.ReadString();
            int value = reader.ReadInt();
            if (!string.IsNullOrEmpty(key))
                counters[key] = value;
        }
        Counters = counters;
    }
}
