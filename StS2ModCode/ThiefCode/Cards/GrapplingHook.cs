using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Modifiers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 爪钩（Grappling Hook）—— **稀有**工具 token：1（0）费技能，**选择一张手牌中的攻击牌，
/// 使其获得：抽 1 张牌**。消耗。
///
/// 三张稀有工具共用"贴效果给手牌"的模板，机制说明见 <see cref="ToolGiftModifier"/>。
/// 作为"攻击牌"的那一类，它的目标最好找（牌组里最多），所以是三者里最稳定能吃到收益的一件 ——
/// 摸到它基本等于"这回合多抽一张"。
///
/// 升级只减费（设计稿的 `1（0）费`）。
/// </summary>
public sealed class GrapplingHook : ThiefTool
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];

    public GrapplingHook()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            card => card.Type == CardType.Attack,
            this)).FirstOrDefault();

        //手牌里没有攻击牌（或玩家没选）——什么都不发生，本牌的"消耗"照常生效。
        if (chosen is null) return;

        CardModifier.AddModifier<GrapplingHookGift>(chosen, 1);   // 1 = 贴一次；再贴会并进同一件、Amount +1
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
