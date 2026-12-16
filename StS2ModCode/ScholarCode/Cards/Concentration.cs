using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 聚能（Concentration）——稀有技能：2 费（2026-12-02 作者由 3 费下调）。
/// **你的下一张法术牌额外受到 3（4）点智慧加成。**（可叠加、可跨回合保留、整叠消耗）
/// 加成由 SpellWisdom 查询，卡面、费用与结算使用同一数值。
/// </summary>
public sealed class Concentration : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Bonus", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)
        ]);

    public Concentration()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<ConcentrationPower>(
            choiceContext, owner.Creature, DynamicVars["Bonus"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Bonus"].UpgradeValueBy(1m);
}
