using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Character;

/// <summary>
/// 吟游诗人的遗物池（角色池，非共享），已挂载到角色（Bard.cs 的 RelicPool）。
///
/// 归属规则：新遗物类上打 [Pool(typeof(BardRelicPool))] 即自动归入本池
/// （注意：遗物是「每张各自标」，不像卡牌那样标在基类上）。
/// 专属来源：每局玩家只拿 SharedRelicPool + 本池两个池——放这里即只在吟游诗人局出现。
///
/// 稀有度 → 出现来源速查（详见项目根 relics.md）：
///   Common / Uncommon / Rare → 战利品随机（50% / 33% / 17%）
///   Shop → 商店；Starter → 不进任何奖励桶，须角色 StartingRelics 显式挂载
///
/// 首版本池为空（只有 Starter 的鲁特琴，它走 StartingRelics 不进池）。
/// </summary>
public class BardRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => Bard.CardFrameColor;

    /// <summary>能量图标色名：与卡池同一个自定义图标（∴ 分隔符触发自定义图标分支）。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（遗物售价计数），74×74 PNG。</summary>
    public override string BigEnergyIconPath => "charui/bard/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/bard/text_energy.png".ImagePath();
}
