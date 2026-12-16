using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 弱化术（Weakening Spell）——普通技能，**法术**：2 费，
/// 给予 3（4）+智慧 层虚弱与 3（4）+智慧 层易伤，消耗。
///
/// 两个数值都是蓝色（受智慧影响），升级各自 +1。
/// </summary>
public sealed class WeakeningSpell : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("WeakBase", 3m),
        new DynamicVar("VulnBase", 3m),
        new WisdomScaledVar("CalculatedWeak", "WeakBase").WithMultiplier(WisdomMultiplier),
        new WisdomScaledVar("CalculatedVulnerable", "VulnBase").WithMultiplier(WisdomMultiplier)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromPower<WeakPower>(),
            HoverTipFactory.FromPower<VulnerablePower>()
        ]);

    public WeakeningSpell()
        : base(2, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner) return;

        decimal weak = ((CalculatedVar)DynamicVars["CalculatedWeak"]).Calculate(null);
        decimal vulnerable = ((CalculatedVar)DynamicVars["CalculatedVulnerable"]).Calculate(null);

        if (weak > 0m)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, target, weak, owner.Creature, this);
        }

        if (vulnerable > 0m)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, vulnerable, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["WeakBase"].UpgradeValueBy(1m);
        DynamicVars["VulnBase"].UpgradeValueBy(1m);
    }

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
