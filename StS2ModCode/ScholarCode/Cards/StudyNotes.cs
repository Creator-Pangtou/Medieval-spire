using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 研习笔记（Study Notes）——罕见技能：1 费，
/// **将你手牌中的 1 张牌变化为书签（+）**——小括号 = 升级后：
/// 基础版变出的普通**书签**，升级版才是**书签+**。
///
/// 替换牌先生成战斗克隆，升级版再 `CardCmd.Upgrade` 到位，
/// 最后用 `CardCmd.Transform` 原地顶替（同一牌堆同一位置）。
/// </summary>
public sealed class StudyNotes : ScholarCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromCard<BookmarkToken>(IsUpgraded)]);

    public StudyNotes()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            owner,
            new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1),
            filter: null,
            source: this)).FirstOrDefault();
        if (chosen is null) return;

        CardModel bookmark = state.CreateCard(ModelDb.Card<BookmarkToken>(), owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(bookmark);
        }

        await CardCmd.Transform(chosen, bookmark);
    }
}
