using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Character;

/// <summary>
/// 学者的遗物池（角色池，非共享），已挂载到角色（Scholar.cs 的 RelicPool）。
///
/// 归属规则：新遗物类上打 [Pool(typeof(ScholarRelicPool))] 即自动归入本池
/// （注意：遗物是「每张各自标」，不像卡牌那样标在基类上）。
/// 专属来源：每局玩家只拿 SharedRelicPool + 本池两个池——放这里即只在学者局出现。
///
/// 稀有度 → 出现来源速查（详见 docs/relics.md）：
///   Common / Uncommon / Rare → 战利品随机（50% / 33% / 17%）
///   Shop → 商店；Starter → 不进任何奖励桶，须角色 StartingRelics 显式挂载
///
/// **当前本池里只有一件 Starter（学徒典籍 ApprenticeTome）**，它不进奖励桶；
/// 后续接 Common/Uncommon/Rare 遗物时照 docs/relics.md 的清单走。
/// </summary>
public class ScholarRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => Scholar.CardFrameColor;

    /// <summary>能量图标（同卡池，见 <see cref="ScholarCardPool.EnergyColorName"/>）。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    public override string BigEnergyIconPath => "charui/scholar/big_energy.png".ImagePath();

    public override string TextEnergyIconPath => "charui/scholar/text_energy.png".ImagePath();
}
