using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Character;

/// <summary>
/// 瘟疫医生的专属卡池（角色池，非共享）。
/// 卡背颜色由 ShaderColor（HSV shader）决定——把默认 "card_frame_red" 的 HSV 换成瘟疫绿。
/// 能量图标暂时复用无色的，等有 .pck 资源后可换成专属贴图。
/// </summary>
public class PlagueDoctorCardPool : CustomCardPoolModel
{
    /// <summary>内部标识（非显示名）。</summary>
    public override string Title => PlagueDoctor.CharacterId;

    /// <summary>卡背颜色：瘟疫绿。</summary>
    public override Color ShaderColor => PlagueDoctor.Color;

    /// <summary>牌库/卡组界面的小卡图标颜色。</summary>
    public override Color DeckEntryCardColor => PlagueDoctor.Color;

    /// <summary>角色池不是无色池。</summary>
    public override bool IsColorless => false;

    /// <summary>
    /// 能量图标颜色名。返回 `分类∴条目` 的特殊格式（BaseLib 约定）：
    /// 当含分隔符 ∴ 时，BaseLib 的 CustomEnergyIconPatches 会走本池的
    /// BigEnergyIconPath / TextEnergyIconPath 自定义图标，而不是原版 public 色板。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（卡面费用计数），74×74 PNG。</summary>
    public override string BigEnergyIconPath => "charui/plague_doctor/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/plague_doctor/text_energy.png".ImagePath();
}