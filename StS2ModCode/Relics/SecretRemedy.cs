using BaseLib.Utils; // Pool 特性
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 神秘香囊（Mysterious Sachet）——瘟疫医生的起始遗物。
/// 型号：神秘档（香料按此档给值，治愈草=3 层再生）· 3 槽。
/// 开局默认装载：治愈草入玩家收藏并装槽 1（玩家级数据，见 Spices.SpiceLoadout，升级替换后保留）。
/// 其余行为（开战触发、动态描述行、休息处选项）由 SachetRelic 基类统一实现。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class SecretRemedy : SachetRelic
{
    public override SachetGrade Grade => SachetGrade.Mysterious;

    public override int BaseSlotCount => 3;
}
