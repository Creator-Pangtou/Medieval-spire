using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using StS2Mod.ScholarCode.Patches;
using StS2Mod.ScholarCode.Utils;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 书签（Bookmark）——衍生 token：0 费技能，**保留 + 消耗**。
/// 升级 1（2）张手牌，并让它们**在本回合**不弃置（单回合保留）。
/// 由初始遗物「学徒典籍」每场战斗开始时生成 1 张。
///
/// 张数用 <c>CardsVar</c>：初始 1，升级 +1（设计稿 2026-11-22 的「1（2）」）。
///
/// 池归到本体的 <see cref="TokenCardPool"/>（照盗贼工具的口径）：
/// 它是衍生牌、不该出现在学者的卡牌奖励里，但要能在百科的「衍生牌」栏看到。
/// `[Pool]` 在派生类上覆盖基类的那个 —— 实测只取最派生的一条。
///
/// 选择走多人同步的 `CardSelectCmd.FromHand`，候选**包含已升级的牌**（选中只给保留）：
///   · 基础版（1 张）：这次选择切到 `NPlayerHand.Mode.UpgradeSelect`（照武装），
///     选中即显示本体自带的「升级前/后」对比面板；
///   · 升级版（2 张）：本体 UpgradeSelect 只支持单选，所以走**一次多选**（SimpleSelect），
///     选牌期间悬停可升级的牌会显示同一块对比面板（`BookmarkHoverUpgradePreviewPatch`）。
/// ⚠️ 别改回"逐张 `FromHandForUpgrade` 循环"——分两次选会让第一张选中的牌消失（2026-11-25 踩过）。
/// </summary>
[Pool(typeof(TokenCardPool))]
public sealed class BookmarkToken : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    public BookmarkToken()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int handCount = PileType.Hand.GetPile(owner).Cards.Count;
        if (handCount <= 0) return;

        int wanted = Math.Clamp(DynamicVars.Cards.IntValue, 1, handCount);

        // 候选**包含已升级的牌**（选中后升级是空操作，只给保留）。
        // · 1 张：切 UpgradeSelect 面板（照武装），选中即显示升级前后对比；
        //   已满级的牌靠 UpgradeInternalGuardPatch 保持"前后一致"，不会出现越级预览。
        // · 2 张（书签+）：UpgradeSelect 只支持单选，改成**一次多选**（SimpleSelect）；
        //   选牌期间悬停可升级的牌会显示本体同一块升级前后面板（BookmarkHoverUpgradePreviewPatch）。
        //
        // ⚠️ `source: null!` 是刻意的：本体会把"选中的牌回手"推迟到这个 source 的
        // `ExecutionFinished`（某次后续钩子分发）才做；那一步和出牌/弃牌的 UI 更新交错，
        // 偶发会把选中牌的节点弄丢（作者报的"魔法匕首消失"）。传 null 让本子在选牌结束时
        // **立刻**把牌还回手牌，我们再升级，时序就简单了。
        IEnumerable<CardModel> chosen;
        if (wanted == 1)
        {
            UpgradePreviewSelection.Active = true;
            try
            {
                chosen = await CardSelectCmd.FromHand(
                    choiceContext,
                    owner,
                    new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1),
                    filter: null,
                    source: null!);
            }
            finally
            {
                UpgradePreviewSelection.Active = false;
                UpgradePreviewSelection.HideHoverPreview();
            }
        }
        else
        {
            UpgradePreviewSelection.HoverPreview = true;
            try
            {
                chosen = await CardSelectCmd.FromHand(
                    choiceContext,
                    owner,
                    new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, wanted),
                    filter: null,
                    source: null!);
            }
            finally
            {
                UpgradePreviewSelection.HoverPreview = false;
                UpgradePreviewSelection.HideHoverPreview();
            }
        }

        foreach (CardModel card in chosen)
        {
            // 普通牌升级一次即满级；魔法匕首这类"可多次升级"的牌每选一次升一级（作者 2026-11-30 确认）。
            CardCmd.Upgrade(card);
            card.GiveSingleTurnRetain();
        }

        //兜底：选中的牌必须回到手牌 UI。极少数情况下节点没回来（就是"魔法匕首消失"），
        //按模型重建一个节点补进手牌（GetCardHolder 已包含选牌区/入队区，不会重复建）。
        HandSelectionSafety.RestoreMissingHandNodes(owner, chosen);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
