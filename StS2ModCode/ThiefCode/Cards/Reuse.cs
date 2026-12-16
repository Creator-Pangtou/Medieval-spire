using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Utils;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 复用（Reuse）—— 罕见技能：1 费，从**弃牌堆**中选择 2（3）张**其他颜色**的牌放入手牌。
///
/// ## "其他颜色"这次要逐张判，所以判据写在这里
/// 别的牌（随机应变 / 一掷千金 / 手法）是"从池子里取候选"，天然只遍历角色池，
/// 不需要逐张判定；这张要过滤**弃牌堆里已有的牌**，所以得有个谓词：
/// `card.Pool` 必须**是别的角色的角色池** —— `UnlockState.CharacterCardPools` 只含角色池，
/// 因此"在其中 + 不是**自己那池**"恰好等于「非**本职业**卡池 **且不含无色**」。
/// 其他牌（随机应变 / 一掷千金 / 手法…）取候选时也是 `CharacterCardPools` 去掉
/// `Owner.Character.CardPool` —— 本牌的判据与它们同一口径：对盗贼（本牌的归属职业）来说即
/// "非盗贼池"，其他职业拿到本牌时同样排除**自己的**职业池（2026-10-30 作者确认按此口径）。
/// （无色/Token/事件/状态/诅咒池都不在 `CharacterCardPools` 里，天然被排除 ✓。）
///
/// ## 选牌器：`FromCombatPile` + filter + `CardPileCmd.Add(..., Hand)`
/// 与本体的"从弃牌堆捞牌"效果同一套；弃牌堆里一张符合条件的都没有时返回空列表，
/// 不会卡住、也不抛异常。
/// </summary>
public sealed class Reuse : ThiefCard
{
    public Reuse()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>抽/捞的张数：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardModel> picked = [.. await CardSelectCmd.FromCombatPile(
            choiceContext,
            PileType.Discard.GetPile(Owner),
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, DynamicVars.Cards.IntValue),
            IsOtherColor)];

        //弃牌堆里没有符合条件的牌（或玩家一张都没选）——本牌什么也不做。
        if (picked.Count == 0) return;

        await CardPileCmd.Add(picked, PileType.Hand);
    }

    /// <summary>
    /// 「其他颜色」的逐张判据（定义见类注释）。
    /// 2026-10-12 起多一道：**玩家在模组配置里屏蔽掉的角色**也不再算"其他颜色"的来源
    /// （<see cref="StealFilter"/>）。这条跟"黑名单不过滤"那条不冲突 —— 黑名单管"这张牌有没有用"，
    /// 玩家屏蔽管"我不想看见这个角色的牌"。
    /// </summary>
    private bool IsOtherColor(CardModel card)
        => card.Pool != Owner.Character.CardPool
           && Owner.UnlockState.CharacterCardPools.Contains(card.Pool)
           && !StealFilter.IsCardBlocked(card, Owner);

    /// <summary>升级：捞 2 → 3 张（设计稿的 `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
