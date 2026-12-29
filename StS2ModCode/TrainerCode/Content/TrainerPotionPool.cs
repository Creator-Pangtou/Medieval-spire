using BaseLib.Abstracts;

namespace TrainerMod.Content;

/// <summary>
/// 驯兽师专属药水通过 Pool 属性加入本池。
/// </summary>
public class TrainerPotionPool : CustomPotionPoolModel
{
    public override Godot.Color LabOutlineColor => Trainer.ThemeBrown;
    public override string EnergyColorName => BaseLib.Patches.UI.CustomEnergyIconPatches.GetEnergyColorName(Id);
    public override string BigEnergyIconPath => Trainer.EnergyDir + "big_energy.png";
    public override string TextEnergyIconPath => Trainer.InlineEnergyPath;
}
