using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 门道（Knack）——罕见能力：1 费，虚无，升级移除虚无。
/// **回合结束时，升级 1 张手牌并在本回合将其保留。**
/// 可叠加（N 层 = 回合结束选 N 张）；**玩家自选**，已升级/已满级的牌也能选（只给保留）。
/// </summary>
public sealed class Knack : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<KnackPower>("Knack", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(CardKeyword.Retain)
        ]);

    public Knack()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<KnackPower>(
            choiceContext, owner.Creature, DynamicVars["Knack"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Ethereal);
}
