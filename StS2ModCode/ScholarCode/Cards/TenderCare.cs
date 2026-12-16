using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Modifiers;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 呵护（Tender Care）——稀有技能：1（0）费，**消耗**。
/// 获得 5 点格挡。**使一张手牌获得保留和守藏：这张牌的耗能减少 e。**
///
/// 这是给**任意手牌**追加守藏效果：目标获得 Retain + Hoard 关键词，并在
/// <see cref="HoardEffects"/> 打一层「呵护标记」——每次它被保留，耗能 -1（可叠加）。
/// 若目标本来就有守藏，两条效果**追加并存**（作者 2026-11-24 确认）。
/// 非学者牌的标记结算由隐藏的 <see cref="CareHoardPower"/> 负责。
///
/// **卡面文本**：`守藏` 是自定义关键词、游戏不会自动排进卡面（2026-11-26 作者反馈
/// "只添加了保留，没有守藏的文本"），所以额外贴一个 <see cref="TenderCareHoard"/> 挂件：
/// 它往卡面追加一行「守藏：这张牌的耗能减少 e」并挂「守藏」关键词的 hover。
/// 效果本体仍以标记（SpireField）为准，挂件只负责显示。
/// </summary>
public sealed class TenderCare : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(CardKeyword.Retain),
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)
        ]);

    public TenderCare()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        if (PileType.Hand.GetPile(owner).Cards.Count == 0) return;

        LocString prompt = new("cards", Id.Entry + ".selectionScreenPrompt");
        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            owner,
            new CardSelectorPrefs(prompt, 1),
            filter: null,
            source: this)).FirstOrDefault();
        if (chosen is null) return;

        //词条照设计稿：保留 + 守藏（守藏是自定义关键词、卡面不自动显示，文本由下面的挂件补）。
        CardCmd.ApplyKeyword(chosen, CardKeyword.Retain, ScholarKeywords.Hoard);
        HoardEffects.AddCareMark(chosen, 1);

        //卡面文本（守藏那行 + hover）由挂件承载；失败也不影响效果（标记已打上）。
        try
        {
            CardModifier.AddModifier<TenderCareHoard>(chosen, 1);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 呵护挂件施加失败（守藏效果仍由标记维持）: {e.Message}");
        }

        await PowerCmd.Apply<CareHoardPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this, silent: true);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
