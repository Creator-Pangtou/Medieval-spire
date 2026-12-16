using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 阅览（Browse）——普通攻击：1 费，造成 8（11）点伤害，
/// **将 2 张书签加入你的手牌**，消耗。
///
/// 书签是战斗克隆（`CombatState.CreateCard`），走 `AddGeneratedCardToCombat` 逐张入手；
/// 手牌已满时由引擎自己处理（加不进去的牌不会进战斗）。
/// </summary>
public sealed class Browse : ScholarCard
{
    private const int BookmarkCount = 2;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromCard<BookmarkToken>()]);

    public Browse()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner || CombatState is not { } state) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        for (int i = 0; i < BookmarkCount; i++)
        {
            CardModel bookmark = state.CreateCard(ModelDb.Card<BookmarkToken>(), owner);
            await CardPileCmd.AddGeneratedCardToCombat(bookmark, PileType.Hand, owner);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);
}
