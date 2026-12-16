using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 学富五车（Well Read）——稀有能力：1（0）费，
/// **在你的回合结束时，每有一张手牌，获得 1 点格挡**（每张固定 1，升级只降费；
/// 实际结算在 <see cref="WellReadPower"/>）。
/// </summary>
public sealed class WellRead : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WellReadPower>("Block", 1m)
    ];

    public WellRead()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<WellReadPower>(
            choiceContext, owner.Creature, DynamicVars["Block"].BaseValue, owner.Creature, this);
    }

    /// <summary>升级只降 1 费（设计稿：1（0）费）；每张格挡固定 1，不变。</summary>
    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
