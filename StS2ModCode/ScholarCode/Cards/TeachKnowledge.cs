using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 传授知识（Teach Knowledge）——0 费罕见技能，**多人模式专属**，消耗（升级后去掉消耗）。
/// 升级**另一名玩家**的全部手牌。
///
/// · 目标类型 <see cref="TargetType.AnyAlly"/>：只能选另一名玩家（多人的选人高亮由引擎处理）；
/// · 只升级可升级的牌；已经是升级版的牌 `CardCmd.Upgrade` 本身就是空操作；
/// · 升级是同步命令（`CardCmd.Upgrade` 返回 void），所有客户端对同一张牌实例执行，联机一致。
/// </summary>
public sealed class TeachKnowledge : ScholarCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint
        => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public TeachKnowledge()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target?.Player is not { } ally) return Task.CompletedTask;

        //手牌在选目标后可能被别的效果动过：先快照再逐个升级。
        foreach (CardModel card in PileType.Hand.GetPile(ally).Cards.ToList())
        {
            if (!card.IsUpgradable) continue;
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        return Task.CompletedTask;
    }

    /// <summary>升级：去掉消耗（设计稿「升级后去掉消耗」）。</summary>
    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Exhaust);
}
