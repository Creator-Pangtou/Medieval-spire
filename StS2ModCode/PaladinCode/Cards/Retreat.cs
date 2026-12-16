using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 撤退（Retreat）——罕见技能：0 费，消耗。
/// 失去 2（3）层荣耀，抽 2（3）张牌。
/// 失去荣耀走 <see cref="GloryHelper.AddAsync"/>，照常触发「还击」的掉伤害与
/// 「神圣打击」的减费，并受下限约束。
/// </summary>
public sealed class Retreat : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Glory", 2m),
        new CardsVar(2)
    ];

    public Retreat()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GloryHelper.AddAsync(
            choiceContext, Owner.Creature, -(int)DynamicVars["Glory"].BaseValue, Owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Glory"].UpgradeValueBy(1m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
