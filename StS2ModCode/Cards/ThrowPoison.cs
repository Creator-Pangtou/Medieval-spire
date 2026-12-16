using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.StS2ModCode.Utils;

using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 投掷毒药（Throw Poison）——0 费技能，普通卡。
/// 给予目标 7（10）层疫病。可对任意生物（敌人或自己）使用。消耗。
/// </summary>
public sealed class ThrowPoison : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlaguePower>(7m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, PlagueDoctorKeywords.Anyone];

    public ThrowPoison()
        : base(0, CardType.Skill, CardRarity.Common, CustomTargetType.Anyone)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //任意目标卡：目标丢失时兜底自动选第一个敌人（同猛毒，2026-12-06）。
        if (ResolveAnyoneTarget(cardPlay.Target, "投掷毒药") is not { } target) return;

        await SafeAnim.Trigger(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        await PowerCmd.Apply<PlaguePower>(choiceContext, target, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：疫病 7→10。
        DynamicVars["PlaguePower"].UpgradeValueBy(3m);
    }
}