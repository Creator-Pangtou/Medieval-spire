using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Character;

/// <summary>
/// 圣骑士的遗物池（角色池，非共享），已挂载到角色（Paladin.cs 的 RelicPool）。
///
/// 归属规则：新遗物类上打 [Pool(typeof(PaladinRelicPool))] 即自动归入本池
/// （注意：遗物是「每张各自标」，不像卡牌那样标在基类上）。
/// 专属来源：每局玩家只拿 SharedRelicPool + 本池两个池——放这里即只在圣骑士局出现。
///
/// 稀有度 → 出现来源速查（详见项目根 relics.md）：
///   Common / Uncommon / Rare → 战利品随机（50% / 33% / 17%）
///   Shop → 商店；Starter → 不进任何奖励桶，须角色 StartingRelics 显式挂载
///
/// **本轮（骨架）本池里只有一件 Starter（十字吊坠）**，它不进奖励桶；
/// 后续接 Common/Uncommon/Rare 遗物时照 relics.md 的七步清单走，模板在 StS2ModCode/Relics/Templates/。
/// </summary>
public class PaladinRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => Paladin.CardFrameColor;

    /// <summary>能量图标（同卡池，见 <see cref="PaladinCardPool.EnergyColorName"/>）。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    public override string BigEnergyIconPath => "charui/paladin/big_energy.png".ImagePath();

    public override string TextEnergyIconPath => "charui/paladin/text_energy.png".ImagePath();
}
