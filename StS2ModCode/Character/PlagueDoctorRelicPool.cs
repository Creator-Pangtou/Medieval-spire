using BaseLib.Abstracts;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Character;

/// <summary>
/// 瘟疫医生的遗物池（角色池，非共享），已挂载到角色（PlagueDoctor.cs 的 RelicPool）。
///
/// 归属规则：新遗物类上打 [Pool(typeof(PlagueDoctorRelicPool))] 即自动归入本池
/// （ModelDb.Init 实例化时经 BaseLib 自动注册，无需任何手动注册代码）。
/// 专属来源：每局玩家只拿 SharedRelicPool + 本池两个池——放这里即只在瘟疫医生局出现。
///
/// 稀有度 → 出现来源速查（详见项目根 relics.md）：
///   Common / Uncommon / Rare → 战利品随机（50% / 33% / 17%）
///   Shop → 商店；Starter → 不进任何奖励桶，须角色 StartingRelics 显式挂载
///
/// 新增遗物步骤见 /e/myprogram/tmod/relics.md 的「新增一个遗物的接入清单」；
/// 代码模板在 StS2ModCode/Relics/Templates/。
/// </summary>
public class PlagueDoctorRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => PlagueDoctor.Color;

    /// <summary>能量图标占位（同卡池）。</summary>
    public override string EnergyColorName => "colorless";

    /// <summary>大能量图标（遗物售价/计数），74×74 PNG。</summary>
    public override string BigEnergyIconPath => "charui/plague_doctor/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/plague_doctor/text_energy.png".ImagePath();
}