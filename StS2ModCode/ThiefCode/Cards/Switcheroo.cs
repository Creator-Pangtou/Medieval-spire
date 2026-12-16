using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 偷换（Switcheroo）—— 普通技能：1 费，**选择至多 3（4）张手牌**，把它们放到**抽牌堆底部**，
/// 然后抽等量的牌。
///
/// ## 它是"洗牌"而不是"抽牌"
/// 换掉的张数与抽回的张数**相等**，所以手牌数不变 —— 赚的是**过牌的质量**：
/// 把手里当下没用的牌塞回牌库底，换一批新的上来。和「巧手」（升级手牌）不同，
/// 它不消耗任何手牌、也不改变手牌数量，是一张纯粹的"过滤"牌。
///
/// ## "至多 N 张"要写 min/max 两参
/// `CardSelectorPrefs` 有 `(prompt, selectCount)`（恰好 N 张）与 `(prompt, minCount, maxCount)`
/// 两个构造函数 —— 这里必须用后者传 `(0, N)`：min ≠ max 时引擎会自动要求手动确认
/// （`RequireManualConfirmation`），玩家才能"选 2 张就收手"或直接跳过。
///
/// ## 落点：抽牌堆**底部**
/// `CardPileCmd.Add(picked, PileType.Draw, CardPilePosition.Bottom)` —— 设计稿明确写"底部"，
/// 所以别用默认值想当然（默认恰好也是 Bottom，但写出来才不会被将来改动坑到）。
/// 抽牌走 `CardPileCmd.Draw`（与「烟雾弹」同一个入口）。
/// </summary>
public sealed class Switcheroo : ThiefCard
{
    /// <summary>至多换几张：基础 3，升级 4（设计稿的 `3（4）`）。</summary>
    private const string CardsKey = "Cards";

    public Switcheroo()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int max = DynamicVars[CardsKey].IntValue;

        //"至多"= min 0 / max N（见类注释）。filter 传 null：手牌里本来就都是自己的牌，不需要筛。
        List<MegaCrit.Sts2.Core.Models.CardModel> picked =
        [
            .. await CardSelectCmd.FromHand(
                choiceContext,
                Owner,
                new CardSelectorPrefs(SelectionScreenPrompt, 0, max),
                null,
                this)
        ];

        //一张都没选（含直接确认）→ 什么都不做。
        if (picked.Count == 0) return;

        await CardPileCmd.Add(picked, PileType.Draw, CardPilePosition.Bottom);
        await CardPileCmd.Draw(choiceContext, picked.Count, Owner);
    }

    /// <summary>升级：至多 3 → 4 张（设计稿的 `3（4）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[CardsKey].UpgradeValueBy(1m);
    }
}
