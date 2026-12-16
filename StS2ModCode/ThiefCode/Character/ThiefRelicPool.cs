using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ThiefCode.Character;

/// <summary>
/// 盗贼的遗物池（角色池，非共享），已挂载到角色（Thief.cs 的 RelicPool）。
///
/// 归属规则：新遗物类上打 [Pool(typeof(ThiefRelicPool))] 即自动归入本池
/// （注意：遗物是「每张各自标」，不像卡牌那样标在基类上）。
/// 专属来源：每局玩家只拿 SharedRelicPool + 本池两个池——放这里即只在盗贼局出现。
///
/// 稀有度 → 出现来源速查（详见项目根 relics.md）：
///   Common / Uncommon / Rare → 战利品随机（50% / 33% / 17%）
///   Shop → 商店；Starter → 不进任何奖励桶，须角色 StartingRelics 显式挂载
///
/// **本轮（骨架）本池为空、也没有起始遗物**——盗贼还一件遗物都没有。
/// 接第一件遗物时照 relics.md 第 104 行起的七步清单走，模板在 StS2ModCode/Relics/Templates/。
/// </summary>
public class ThiefRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => Thief.CardFrameColor;


    /// <summary>
    /// 能量图标色名：与卡池同一个自定义图标（∴ 分隔符触发自定义图标分支）。
    /// ⚠️ 必须与下面两条 <c>*EnergyIconPath</c> 同时存在——**路径为空就放行到原版逻辑**，
    /// 去查不存在的 `energy_STS2MOD∴…tres` → 图标坏掉。详见 ThiefCardPool 的说明。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（遗物售价计数），74×74。</summary>
    public override string BigEnergyIconPath => "charui/thief/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24。</summary>
    public override string TextEnergyIconPath => "charui/thief/text_energy.png".ImagePath();
}
