using BaseLib.Abstracts;

namespace TrainerMod.Content;

/// <summary>
/// 驯兽师的遗物池（角色池，非共享）。
///
/// 归属规则：新遗物类上打 <c>[Pool(typeof(TrainerRelicPool))]</c> 即自动归入本池
/// （遗物是「每张各自标」，不像卡牌那样标在基类上）。
/// 专属来源：每局玩家只拿 `SharedRelicPool` + 本池两个池 —— 放在本池的遗物只在驯兽师局出现。
///
/// ⚠️ 旧代码把骨哨塞进了 <c>NecrobinderRelicPool</c>（亡灵契约师池），
/// 结果是**玩亡灵契约师也会掉骨哨**。已改为本池 + Starter 稀有度（Starter 不进奖励桶，
/// 只靠角色 <c>StartingRelics</c> 显式挂载）。
/// </summary>
public class TrainerRelicPool : CustomRelicPoolModel
{
    public override Godot.Color LabOutlineColor => Trainer.ThemeBrown;

    public override string EnergyColorName => BaseLib.Patches.UI.CustomEnergyIconPatches.GetEnergyColorName(Id);
    public override string BigEnergyIconPath => Trainer.EnergyDir + "big_energy.png";
    public override string TextEnergyIconPath => Trainer.InlineEnergyPath;
}
