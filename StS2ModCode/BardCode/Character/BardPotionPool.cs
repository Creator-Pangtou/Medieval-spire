using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Character;

/// <summary>
/// 吟游诗人的药水池（角色池，非共享）。
/// 专属药水通过 [Pool(typeof(BardPotionPool))] 自动加入本池。首版本池为空。
/// </summary>
public class BardPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => Bard.CardFrameColor;

    /// <summary>能量图标色名：与卡池同一个自定义图标（∴ 分隔符触发自定义图标分支）。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（药水价格计数），74×74 PNG。</summary>
    public override string BigEnergyIconPath => "charui/bard/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/bard/text_energy.png".ImagePath();
}
