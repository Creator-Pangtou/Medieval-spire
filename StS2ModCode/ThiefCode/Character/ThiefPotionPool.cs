using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ThiefCode.Character;

/// <summary>
/// 盗贼的药水池（角色池，非共享）。
/// 专属药水通过 [Pool(typeof(ThiefPotionPool))] 自动加入本池。本轮（骨架）本池为空。
/// </summary>
public class ThiefPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => Thief.CardFrameColor;


    /// <summary>
    /// 能量图标色名：与卡池同一个自定义图标（∴ 分隔符触发自定义图标分支）。
    /// ⚠️ 必须与下面两条 <c>*EnergyIconPath</c> 同时存在——**路径为空就放行到原版逻辑**，
    /// 去查不存在的 `energy_STS2MOD∴…tres` → 图标坏掉。详见 ThiefCardPool 的说明。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（药水价格计数），74×74。</summary>
    public override string BigEnergyIconPath => "charui/thief/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24。</summary>
    public override string TextEnergyIconPath => "charui/thief/text_energy.png".ImagePath();
}
