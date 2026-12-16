using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Character;

/// <summary>
/// 学者的药水池（角色池，非共享）。
/// 专属药水通过 [Pool(typeof(ScholarPotionPool))] 自动加入本池。骨架期本池为空。
/// </summary>
public class ScholarPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => Scholar.CardFrameColor;

    /// <summary>能量图标（同卡池，见 <see cref="ScholarCardPool.EnergyColorName"/>）。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    public override string BigEnergyIconPath => "charui/scholar/big_energy.png".ImagePath();

    public override string TextEnergyIconPath => "charui/scholar/text_energy.png".ImagePath();
}
