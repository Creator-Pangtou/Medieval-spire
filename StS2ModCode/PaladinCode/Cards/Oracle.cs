using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神谕（Oracle）——〈信仰不灭〉完成后的 Token 技能。
/// 0 费：获得 2 点能量，抽 2 张牌；升级获得**固有**（设计稿括号内关键词＝升级后才获得）。
/// 只通过变化生成，不进图鉴/奖励/战斗随机生成。
/// </summary>
public sealed class Oracle : PaladinCard
{
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2),
        new CardsVar(2)
    ];

    public Oracle()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);
}
