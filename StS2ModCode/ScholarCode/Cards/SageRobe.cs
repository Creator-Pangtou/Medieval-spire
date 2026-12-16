using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 先哲法袍（Sage Robe）——稀有**能力**：2（1）费。
/// **枯竭还会使你受到的伤害降低 25%。**（不可叠加）
///
/// 结算在 <see cref="SageRobePower"/>：`ModifyDamageMultiplicative` 在"自己身上有枯竭"时
/// 把所有受到的伤害 ×0.75（不做攻击过滤，状态牌/自伤同样降低）。
/// </summary>
public sealed class SageRobe : ScholarCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)
        ]);

    public SageRobe()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<SageRobePower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
