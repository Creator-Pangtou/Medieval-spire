using System.Collections.Generic;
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
/// 藏书阁（Scriptorium）——罕见能力：1 费。
/// **每回合你打出的第一张法术牌额外受到 1（2）点智慧加成，可叠加。**
/// （2026-12-05 作者改版：旧版是「回合结束时每有一张手牌，随机造成 1（2）点伤害」。）
/// 加成由 SpellWisdom 查询，卡面、费用与结算使用同一数值。
/// </summary>
public sealed class Scriptorium : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("BonusPerStack", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Spell),
            HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)
        ]);

    public Scriptorium()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<ScriptoriumPower>(
            choiceContext, owner.Creature, DynamicVars["BonusPerStack"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["BonusPerStack"].UpgradeValueBy(1m);
}
