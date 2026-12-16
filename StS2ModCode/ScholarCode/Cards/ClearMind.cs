using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 清晰术（Clear Mind）——普通技能，**法术**：3 费。
/// **获得 2（3）+智慧 点能量。**
///
/// 数值全是蓝色（受智慧影响）：基础 2，升级 +1；
/// 描述写成「获得[blue]N[/blue]e」：数字用 `{CalculatedEnergy:diff()}`（升级标绿），
/// 后面跟**普通**能量图标（2026-11-29 作者口径：统一不再用蓝色能量图标）。
/// </summary>
public sealed class ClearMind : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("EnergyBase", 2m),
        new ScholarEnergyVar("CalculatedEnergy", "EnergyBase").WithMultiplier(WisdomMultiplier)
    ];

    public ClearMind()
        : base(3, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int energy = ((ScholarEnergyVar)DynamicVars["CalculatedEnergy"]).Amount;
        if (energy <= 0) return;

        await PlayerCmd.GainEnergy(energy, owner);
    }

    protected override void OnUpgrade()
        => DynamicVars["EnergyBase"].UpgradeValueBy(1m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
