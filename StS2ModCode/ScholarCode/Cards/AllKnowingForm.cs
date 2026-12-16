using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 全知形态（All-Knowing Form）——稀有**能力**：3 费。
/// **保留**为升级后获得（2026-11-29 作者改：基础不再保留；升级加保留，**不再获得固有**）。
/// **每回合开始时，随机打出抽牌堆中的 1 张牌然后将其放入手牌。**
/// **守藏**：选择抽牌堆中的 1 张牌将其消耗。
///
/// 回合开始的随机打出/入手在 <see cref="AllKnowingFormPower"/>（可叠加）；
/// 守藏选择在本卡自己的 <see cref="OnHoardRetainedAsync"/>（回合末弃牌前结算）。
/// </summary>
public sealed class AllKnowingForm : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<AllKnowingFormPower>("Form", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public AllKnowingForm()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<AllKnowingFormPower>(
            choiceContext, owner.Creature, DynamicVars["Form"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);

    /// <summary>
    /// 守藏：选择抽牌堆中的 1 张牌将其消耗。
    ///
    /// ⚠️ 选完必须把**本卡的节点**送回手牌（<see cref="HandSelectionSafety.ReturnCardNodeToHand"/>）：
    /// 手牌里的牌触发选牌时，引擎会把本卡节点缩小挪到出牌区做"思考中"动画，恢复时把节点
    /// reparent 到 PlayContainer 并飞向出牌区（`ReAddCardAfterPlayerChoice` 只服务真正的出牌流程）；
    /// 守藏是 `GenericHookGameAction`，没有出牌流程把节点放回来 → 本卡永远停在屏幕中央
    /// （2026-12-10 玩家报"全知形态卡在屏幕中间"）。放在 Exhaust 之前，手牌立刻归位。
    /// </summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;

        CardPile drawPile = PileType.Draw.GetPile(owner);
        if (drawPile.Cards.Count == 0) return;

        LocString prompt = new("cards", Id.Entry + ".selectionScreenPrompt");
        CardModel? chosen = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            drawPile,
            owner,
            new CardSelectorPrefs(prompt, 1))).FirstOrDefault();

        // 先把手牌节点送回去（选没选中都要做），再结算消耗动画。
        HandSelectionSafety.ReturnCardNodeToHand(owner, this);

        if (chosen is null) return;

        await CardCmd.Exhaust(choiceContext, chosen);
    }
}
