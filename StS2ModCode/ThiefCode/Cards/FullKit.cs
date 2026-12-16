using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 一应俱全（Full Kit）—— 稀有技能：**1 费**（2026-10-06 用户从 3 费下调），
/// **将每种稀有工具各一张放入手牌，这些牌获得保留**。消耗。
/// 升级后**本牌自己**获得保留（设计稿的 `（保留）`）。
///
/// ## "每种工具"是**枚举关键词**，不是写死的清单
/// 候选取自本体的 `TokenCardPool`（工具都挂在这个池里）里**带 <see cref="ThiefKeywords.Tool"/> 关键词**
/// 的卡 —— 于是将来新加一件工具，只要继承 <see cref="ThiefTool"/>（基类自带那个关键词），
/// 本牌**一行都不用改**。这正是把「工具」做成 keyword 而不是纯文案的理由。
///
/// 池的枚举顺序是"本体 token 在前、模组追加的在后"，而模组那部分的顺序来自 BaseLib 的类型扫描
/// —— 两端一致且稳定，所以多人的 lockstep 不会分叉（**不要**在这里引入任何随机）。
///
/// ## 保留是打在**造出来的那张克隆**上
/// 战斗内动态造出来的牌是临时克隆，给它 `CardCmd.ApplyKeyword(card, CardKeyword.Retain)`
/// 只影响本场战斗的这一张（战斗牌堆清空即还原）。⚠️ 保留必须在牌**进手之后**再打：
/// 先打关键字再入场，入场流程里的重置可能把它抹掉（本体 `PhantomBladesPower` 也是在
/// `AfterCardEnteredCombat` 里补关键字的）。
///
/// `CardCmd.ApplyKeyword` 是**同步**方法（本体 `CardModel.AddKeyword` 的包装），不需要 await。
/// </summary>
public sealed class FullKit : ThiefCard
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>
    /// 卡面提到「工具」（自定义关键词，只有挂在牌上的才自动带 hover；本牌自己不是工具）
    /// 与「保留」（内置关键词，同样得自己挂）—— 两条都要手写。
    ///
    /// 另外把**三件稀有工具**各自挂一张卡牌 hover（2026-11-12 作者要求）：
    /// 玩家在卡面上就能直接看到本牌会发什么，不用先去百科查。
    /// 候选取法与 <see cref="OnPlay"/> 完全同口径（`ToolRarity == Rare`），
    /// 将来新加稀有工具会自动跟上，不需要改这里。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool),
        .. ThiefTool.ToolsInPool()
            .Where(tool => tool.ToolRarity == CardRarity.Rare)
            .Select(tool => HoverTipFactory.FromCard(tool)),
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public FullKit()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //⚠️ 只取**稀有**工具（2026-10-06 设计稿改的：加了三件稀有工具后，"每种工具"会一次发 9 张，
        //哪怕降到 1 费也过强）。要回到"每种工具"就把这行 `Where(Rarity == Rare)` 去掉 ——
        //那时 `ToolsInPool()` 给的是全部九件，费用得跟着重新掂量。
        //⚠️ 比的是 `ToolRarity`（档次）不是 `Rarity` —— 工具在引擎眼里恒为 `CardRarity.Token`。
        List<CardModel> toolModels =
            [.. ThiefTool.ToolsInPool().Where(tool => tool.ToolRarity == CardRarity.Rare)];

        if (toolModels.Count == 0)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 一应俱全找不到任何稀有工具，这张牌只消耗不生效。");
            return;
        }

        List<CardModel> tools = [];
        foreach (CardModel tool in toolModels)
        {
            tools.Add(combatState.CreateCard(tool, Owner));
        }

        await CardPileCmd.AddGeneratedCardsToCombat(tools, PileType.Hand, Owner);

        //**入场之后**再补保留（见类注释）。
        foreach (CardModel tool in tools)
        {
            CardCmd.ApplyKeyword(tool, CardKeyword.Retain);
        }
    }

    /// <summary>升级：本牌自己获得保留（设计稿把 `（保留）` 写在效果行最前面）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
