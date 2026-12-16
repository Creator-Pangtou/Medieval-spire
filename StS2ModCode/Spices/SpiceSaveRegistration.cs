using System.Collections.Generic;
using BaseLib.Patches.Saves; // ExtendedSaveTypes / ExtendedSaveHandlers
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs; // SerializablePlayer

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 把香料存档接入 BaseLib ExtendedSave。MainFile.Initialize 调用一次（在任一存档动作之前）。
/// 接线（已核实 BaseLib 3.4.5）：
/// - RegisterListSaveType&lt;ModelId&gt;()：注册 List&lt;ModelId&gt; 的 JSON 序列化；
/// - RegisterObjectSaveType&lt;SpiceSaveData&gt;(params FieldFunc...)：
///   按 public 字段名反射建 JsonPropertyInfo（T 需 notnull + 无参构造）；
/// - ExtendedSaveHandlers&lt;Player, SerializablePlayer&gt;.RegisterSave(3 参重载)：
///   T 需 IPacketSerializable + 无参构造；联机序列化自动走接口，JSON 走 save_dict 字典。
/// 注册后存档/联机两条路径自动生效，无需其他挂接。
/// </summary>
public static class SpiceSaveRegistration
{
    /// <summary>玩家附加数据全局唯一 id（含模组名前缀，防冲突）。</summary>
    public const string SaveId = "sts2mod.spices";

    public static void RegisterAll()
    {
        // JSON 序列化类型注册（FieldFunc 泛型实参须与字段运行时类型一致；
        // Equipped 字段声明 List<ModelId?>，可空仅是注解，运行时类型仍为 List<ModelId>）
        ExtendedSaveTypes.RegisterListSaveType<ModelId>();
        ExtendedSaveTypes.RegisterDictionarySaveType<string, int>();
        ExtendedSaveTypes.RegisterObjectSaveType<SpiceSaveData>(
            ExtendedSaveTypes.FieldFunc<SpiceSaveData, List<ModelId>>(nameof(SpiceSaveData.Owned)),
            ExtendedSaveTypes.FieldFunc<SpiceSaveData, List<ModelId>>(nameof(SpiceSaveData.Equipped)),
            ExtendedSaveTypes.FieldFunc<SpiceSaveData, Dictionary<string, int>>(nameof(SpiceSaveData.Counters)));

        // 玩家级附加数据：getter=存档快照（Player.ToSerializable 时跑），setter=载入整量覆盖。
        ExtendedSaveHandlers<Player, SerializablePlayer>.RegisterSave(
            SaveId, SpiceLoadout.Snapshot, SpiceLoadout.Restore);
    }
}
