using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 强忍（Endure）——0 费技能，普通卡。消耗。
/// 获得 2（3）层再生；获得 2 层脆弱（2026-12-02 作者重做：由「12(16) 格挡 + 2 脆弱」改为
/// 「2(3) 再生 + 2 脆弱」，0 费 + 消耗）。
/// </summary>
public sealed class Endure : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RegenPower>(2m),
        new PowerVar<FrailPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>(),
        HoverTipFactory.FromPower<FrailPower>()
    ];

    public Endure()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RegenPower>(
            choiceContext, Owner.Creature, DynamicVars["RegenPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<FrailPower>(
            choiceContext, Owner.Creature, DynamicVars["FrailPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：再生 2→3（脆弱固定 2 层）。
        DynamicVars["RegenPower"].UpgradeValueBy(1m);
    }
}
