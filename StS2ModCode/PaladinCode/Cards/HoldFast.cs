using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 坚守（Hold Fast）——罕见能力：1 费，获得 2(3) 点韧性。
///
/// 常驻韧性（<see cref="TenacityPower"/>），失去生命时按层数减免；
/// 与「坚定打击」的临时韧性叠加，回合末只撤掉临时那一份。
/// </summary>
public sealed class HoldFast : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [PaladinKeywords.Tenacity];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<TenacityPower>(2m)
    ];

    public HoldFast()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<TenacityPower>(
            choiceContext, Owner.Creature, DynamicVars["TenacityPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["TenacityPower"].UpgradeValueBy(1m);
    }
}
