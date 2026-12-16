using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 精进（Refinement）——罕见能力：1 费。
/// **已升级的攻击牌额外造成 2（3）点伤害。已升级的技能牌额外获得 2（3）点格挡。**
///
/// 数值挂在 ScholarRefinementPower 上，按"卡牌来源"判定：
/// 只认自己拥有、已升级、类型为攻击/技能的牌。
/// **可叠加（2026-11-30 作者口径）**：每次打出把本次加成值累加到 power 层数上
/// （2 / 升 3；混打按实际数值相加），层数就是当前总加成、buff 图标直接显示。
///
/// ⚠️ 类名带 Scholar 前缀是**必须的**：Medieval Spire 里有同名卡/能力
/// （精益求精 `Refinement` / `RefinementPower`），两边共用 STS2MOD- 前缀 →
/// entry 相同会在 ModelDb 初始化时抛 DuplicateModelException，整局启动失败（2026-11-29 实机）。
/// </summary>
public sealed class ScholarRefinement : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Bonus", 2m)
    ];

    public ScholarRefinement()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        // Counter 型 power：每次施加把本次加成值加到总层数上（2 / 升 3，可叠加）。
        await PowerCmd.Apply<ScholarRefinementPower>(
            choiceContext, owner.Creature, DynamicVars["Bonus"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Bonus"].UpgradeValueBy(1m);
}
