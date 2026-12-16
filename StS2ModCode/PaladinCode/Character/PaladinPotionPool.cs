using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Character;

/// <summary>
/// 圣骑士的药水池（角色池，非共享）。
/// 专属药水通过 [Pool(typeof(PaladinPotionPool))] 自动加入本池。本轮（骨架）本池为空。
/// </summary>
public class PaladinPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => Paladin.CardFrameColor;

    /// <summary>能量图标（同卡池，见 <see cref="PaladinCardPool.EnergyColorName"/>）。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    public override string BigEnergyIconPath => "charui/paladin/big_energy.png".ImagePath();

    public override string TextEnergyIconPath => "charui/paladin/text_energy.png".ImagePath();
}
