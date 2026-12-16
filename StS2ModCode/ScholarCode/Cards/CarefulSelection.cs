using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 精挑细选（Careful Selection）——普通技能：0 费，**消耗**。
/// **抽 3（4）张牌，丢弃其中未升级的牌。**
///
/// · 抽牌结果直接取 `CardPileCmd.Draw` 的返回值（只含真正抽上手的牌，
///   手牌满了抽不上来的不算）；
/// · 用 `CardCmd.Discard(ctx, IEnumerable)` 一次性丢弃这批里的未升级牌——
///   走正常弃牌流程（触发弃牌相关钩子/动画）。
/// </summary>
public sealed class CarefulSelection : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    public CarefulSelection()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int draw = DynamicVars.Cards.IntValue;
        if (draw <= 0) return;

        IEnumerable<CardModel> drawn = await CardPileCmd.Draw(choiceContext, draw, owner);

        List<CardModel> unupgraded = drawn.Where(c => !c.IsUpgraded).ToList();
        if (unupgraded.Count == 0) return;

        await CardCmd.Discard(choiceContext, unupgraded);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
