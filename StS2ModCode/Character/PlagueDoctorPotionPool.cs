using BaseLib.Abstracts;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Character;

/// <summary>
/// 瘟疫医生的药水池（角色池，非共享）。
/// 专属药水（PotionA/B/C，占位名待设计）通过 [Pool(typeof(PlagueDoctorPotionPool))] 自动加入本池。
/// </summary>
public class PlagueDoctorPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => PlagueDoctor.Color;

    /// <summary>能量图标占位（同卡池）。</summary>
    public override string EnergyColorName => "colorless";

    /// <summary>大能量图标（药水费用/计数），74×74 PNG。</summary>
    public override string BigEnergyIconPath => "charui/plague_doctor/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/plague_doctor/text_energy.png".ImagePath();
}