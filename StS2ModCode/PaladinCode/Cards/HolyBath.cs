using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 圣浴（Sacred Bath）——稀有技能：1 费，**打出并消耗一张随机手牌及其所有同名牌**；
/// 升级后改为**自选手牌中的一张**。自身消耗。
///
/// ## 实现要点
///   · 随机选择走 `Rng.CombatCardSelection`（多人 lockdown 确定性；与盗贼/吟游的随机选牌同流）。
///   · **不过滤可打出性**：状态牌/诅咒牌也能被选中并消耗（用户 2026-11-03 明确要求）；
///     不可打出的牌由 `CardCmd.AutoPlay` 走"直接进结算堆"分支，随后补 `CardCmd.Exhaust`。
///   · **所有同名牌各打出一遍**（2026-12-05 作者口径）：选中的牌先打，其余按手牌 →
///     抽牌堆 → 弃牌堆顺序逐个 <c>CardCmd.AutoPlay</c>（全部免费）。非能力牌设
///     `ExhaustOnNextPlay = true` 让它在结算后进消耗堆；若因不可打出等原因没进消耗堆，
///     再补一次 <c>CardCmd.Exhaust</c>。**能力牌**不设这个标记、也不预搬进结算堆——
///     它的天然落点是 <c>PileType.None</c>（打出即离场，每个复制各结算一次能力）。
///     因此选能力牌时，牌组里的所有同名能力都会各生效一次。
///   · "所有同名牌"按 **Id** 统计，覆盖手牌/抽牌堆/弃牌堆（不含结算堆与消耗堆）。
///     先快照再逐张打出，避免前一张牌的效果改变后面的集合。
///   · 随机/自选都**排除圣浴自身**，避免选择自己造成递归。
///
/// ⚠️ 选牌 UI 的最小/最大都设为 1：`CardSelectorPrefs(prompt, 1)` 即 MinSelect == MaxSelect，
/// 玩家必须选一张才能确认；手牌为空时直接跳过，不弹窗。
/// </summary>
public sealed class HolyBath : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public HolyBath()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // ⚠️ 只排除自身，不筛 CanPlay——状态牌/诅咒牌也要能成为目标。
        List<CardModel> hand = PileType.Hand.GetPile(Owner).Cards
            .Where(c => c != this)
            .ToList();
        if (hand.Count == 0) return;

        CardModel? chosen;
        if (IsUpgraded)
        {
            // source 传 null：选牌收尾（OnSelectModeSourceFinished）会**立即**把选中牌的
            // 手牌节点放回手牌，随后 AutoPlay 再从手牌正常搬走；若传 this，节点会拖到
            // 圣浴结算完之后才放回——此时能力牌已经被 AutoPlay 移出战斗状态，
            // 会在手里留下一个"打不出去"的残影节点（玩家报的"圣浴不能打出能力牌"）。
            chosen = (await CardSelectCmd.FromHand(
                choiceContext,
                Owner,
                new CardSelectorPrefs(SelectionScreenPrompt, 1),
                c => c != this,
                null!)).FirstOrDefault();
        }
        else
        {
            chosen = Owner.RunState.Rng.CombatCardSelection.NextItem(hand);
        }

        if (chosen == null) return;

        // 收集所有同名牌（手牌/抽牌堆/弃牌堆）的快照：选中的那张先打，其余按
        // 手牌 → 抽牌堆 → 弃牌堆的顺序逐个打出。先快照再打，避免前面某张牌的
        // 效果（抽牌、变形、消耗）改变后面的集合。
        List<CardModel> targets = [chosen];
        foreach (PileType pileType in new[] { PileType.Hand, PileType.Draw, PileType.Discard })
        {
            targets.AddRange(pileType.GetPile(Owner).Cards
                .Where(c => c != chosen && c.Id == chosen.Id && !targets.Contains(c)));
        }

        // 逐张打出并消耗。
        // ⚠️ 能力牌的结算落点天然是 PileType.None（打出即离场），不能给它设
        // ExhaustOnNextPlay，也不要在 AutoPlay 之前手动搬进 Play 堆——否则能力牌
        // 会被当成"可消耗牌"处理，出现打不出去/回手的异常。非能力牌设
        // ExhaustOnNextPlay，由 AutoPlay 结算后自己进消耗堆；没进消耗堆的再补一次。
        foreach (CardModel target in targets)
        {
            if (target.HasBeenRemovedFromState) continue;

            // 只打快照时在 手牌/抽牌堆/弃牌堆 里的牌；若前面的牌把它移进了消耗堆
            // （例如某张牌自己的效果清掉了同名牌），就不要再把它从消耗堆捞回来打。
            if (target.Pile is not { } pile
                || (pile.Type != PileType.Hand && pile.Type != PileType.Draw && pile.Type != PileType.Discard))
            {
                continue;
            }

            bool isPower = target.Type == CardType.Power;
            if (!isPower)
            {
                target.ExhaustOnNextPlay = true;
            }

            await CardCmd.AutoPlay(choiceContext, target, null);

            // 正常情况下非能力牌已经进消耗堆、能力牌已经离场（Pile == null）。
            // 若因不可打出/被钩子拦下等原因落到了别的堆，补一次消耗，保证"打完即消耗"。
            if (target.Pile is { } afterPlay && afterPlay.Type != PileType.Exhaust)
            {
                await CardCmd.Exhaust(choiceContext, target);
            }
        }
    }

    protected override void OnUpgrade()
    {
        // 升级只改变选择方式（随机 → 自选），无数值变化。
    }
}
