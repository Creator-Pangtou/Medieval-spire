using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 法力潮汐（Mana Tide）——稀有**能力**，**法术**：*2* 费（受智慧影响），升级添加**固有**。
/// **每当你获得枯竭时，获得 1 点能量。**
///
/// · 费用 = 2 − 智慧（最低 0），卡面数字染蓝；
/// · 触发在 <see cref="ManaTidePower.BeforePowerAmountChanged"/>：任何来源给自己加枯竭
///   （含本卡的透支）都会获得 1 点能量；即使之后被减层压到 0，
///   这次"获得枯竭"依然算数、依然触发；
/// · 本卡自己是法术：没枯竭时才能打出，透支产生的枯竭会在本卡 power 已生效后结算，
///   所以**自己触发枯竭也会拿到能量**（设计稿注释）。
/// </summary>
public sealed class ManaTide : ScholarCard
{
    public override bool WisdomAffectsCost => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("ManaTide", 1m)
    ];

    public ManaTide()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>费用 = 原费用 − 智慧，最低 0（与炎爆术同款）。</summary>
    public override bool TryModifyEnergyCostInCombat(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this) return false;

        decimal wisdom = WisdomOf(this);
        if (wisdom <= 0m) return false;

        decimal reduced = Math.Max(0m, originalCost - wisdom);
        if (reduced == originalCost) return false;

        modifiedCost = reduced;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<ManaTidePower>(
            choiceContext, owner.Creature, DynamicVars["ManaTide"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);
}
