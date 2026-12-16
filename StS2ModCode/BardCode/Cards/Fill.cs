using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 加花（Fill）——1 费技能（罕见）。
/// 选择至多 3 张手牌消耗。在弃牌堆中加入**相同数量**的随机**乐曲**牌（升级后那些牌是升级过的）。
///
/// 音乐里 fill 就是"填空"：把手上不要的牌换成乐曲牌。
///
/// 【选牌】用 <c>CardSelectorPrefs(prompt, 0, 3)</c>——**最小值设 0**：
///  1. 设计稿写的是"至多3张"，所以允许一个都不选；
///  2. 这样也顺手避开了本工程的经典坑——"选牌界面能打开但一个可选项都没有"会把玩家卡死
///     （Reprise 踩过）。min=0 时玩家永远能确认退出。
/// 手牌为空时干脆不开界面，直接返回。
///
/// 【加牌数量】按**实际消耗掉的张数**算，不是固定的 3。
///
/// 【随机乐曲牌池】口径与「灵感」完全一致：角色卡池里带「乐曲」关键词、且允许战斗内生成的牌
/// （<c>FilterForCombat</c> 那一层会挡掉 Token，所以琴音不会出现在这里），
/// 用 <c>Rng.CombatCardSelection</c> 抽取——专门的随机流，多人同步。
///
/// 【特效】加牌走 <c>Add</c> + <c>PreviewCardPileAdd</c> 成对写（详见 OnPlay 里的注释），
/// 缺一半就没有飞牌动画、弃牌堆计数也不刷新。
///
/// 升级**只改生成牌的品质**（普通 → 升级过的），费用与张数都不变。
/// </summary>
public sealed class Fill : BardCard
{
    /// <summary>最多能消耗几张（设计稿的"至多3张"）。</summary>
    private const int MaxExhaust = 3;

    /// <summary>描述里提到的关键词的 hover 说明（2026-09-25 全面审查补齐）。
    /// 描述里提到「乐曲」，但本牌**自己不拥有**该词条（它只是往弃牌堆塞乐曲牌），
    /// 所以引擎不会自动补这条 hover。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    public Fill()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        //手牌为空就别开界面（min=0 虽然退得出去，但空界面没有意义）。
        if (PileType.Hand.GetPile(owner).Cards.Count == 0) return;

        CardModel[] chosen =
        [
            .. await CardSelectCmd.FromHand(choiceContext, owner,
                new CardSelectorPrefs(SelectionScreenPrompt, 0, MaxExhaust), _ => true, this)
        ];

        if (chosen.Length == 0) return;

        foreach (CardModel card in chosen)
        {
            await CardCmd.Exhaust(choiceContext, card);
        }

        //按"实际消耗掉的张数"补回等量的随机乐曲牌，放进弃牌堆。
        //候选池走**吟游的卡池**（不是使用者自己的）：别的角色也可能持有这张牌（万花筒 / 棱彩宝石 /
        //色彩哲学家事件都能把吟游牌交给别的角色），拿使用者卡池会静默取到空集（2026-09-27 统一）。
        List<CardModel> pool = MelodyHelper.BardCardsFor(owner, BardKeywords.Melody);

        if (pool.Count == 0) return;

        Rng rng = owner.RunState.Rng.CombatCardSelection;
        List<CardModel> generated = [];

        for (int i = 0; i < chosen.Length; i++)
        {
            CardModel created = combatState.CreateCard(pool[rng.NextInt(pool.Count)], owner);

            if (IsUpgraded)
            {
                CardCmd.Upgrade(created, CardPreviewStyle.None);
            }

            generated.Add(created);
        }

        //⚠️ 必须成对写：Add 只负责把牌塞进牌堆，**飞牌动画与牌堆计数刷新都在 PreviewCardPileAdd 里**——
        //引擎的 `InvokeCardAddFinished()` 只在飞牌动画落地那一刻广播（NCardFlyVfx 的两个分支），
        //而牌堆计数器（顶栏牌库按钮的 OnPileContentsChanged）订阅的就是 CardAddFinished 事件。
        //少了它：牌"凭空"出现在弃牌堆里，右下角的弃牌数也不涨（玩家报过）。
        //复数重载存在（IReadOnlyList<CardPileAddResult>），≤5 张时不会有横排警告。
        //本体的「愤怒」与本模组的「重复曲」都是这个写法。
        CardCmd.PreviewCardPileAdd(
            await CardPileCmd.AddGeneratedCardsToCombat(generated, PileType.Discard, owner), 1.5f);
    }

    /// <summary>升级只改生成乐曲牌的品质（普通 → 升级过的），费用与张数不变——所以这里什么都不做。</summary>
    protected override void OnUpgrade()
    {
    }
}
