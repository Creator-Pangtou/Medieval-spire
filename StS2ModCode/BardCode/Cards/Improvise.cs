using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 即兴表演（Improvise）——0 费技能（罕见）。
/// 从三张不同耗能的卡牌中选择一张加入你的手牌，使其获得消耗。
/// 升级只移除即兴表演自身的消耗，不升级候选牌。
///
/// 照本体「发现（Discovery）」的流程写：
///  1. 候选池 = 角色卡池里已解锁的牌 → CardFactory.FilterForCombat
///     （它排除 Basic/Ancient/Event，以及 CanBeGeneratedInCombat 为 false 的牌
///      ——琴音就是靠后者被挡掉的）；
///  2. 按**结算费用**分组，取 3 个不同费用的组、**按组内牌数加权**（每张牌等概率），
///     每组随机取一张（分组口径与谱写乐章一致：`EnergyCost.GetResolved()`）；
///  3. `CombatState.CreateCard` 把 canonical 原型变成实例——原型不能直接进牌堆/上选牌界面；
///  4. `CardSelectCmd.FromChooseACardScreen` 弹三选一界面（本体就限最多 3 张）；
///  5. `AddGeneratedCardToCombat` 进手牌（会记进战斗历史，普通过牌堆 Add 不会）。
///
/// 随机流走 <c>RunState.Rng.CombatCardGeneration</c>（与 Discovery 同一个），满足多人 lockstep。
/// </summary>
public sealed class Improvise : BardCard
{
    /// <summary>提供选择的张数。选牌界面最多只接受 3 张。</summary>
    private const int OfferedCount = 3;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    // 未升级时自身关键词已有提示，升级后仍需解释生成牌的消耗。
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsUpgraded ? [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)] : [];

    public Improvise()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        //候选池 = **使用者自己的角色卡池**（2026-09-27 作者裁定，与其余几处刻意不同）：
        //即兴表演是"就地取材"——随机抽的是**你这个角色**会弹的东西；别的角色拿到这张牌时，
        //抽的就是他们自己卡池里的牌，而不是吟游的曲库。
        List<CardModel> pool =
        [
            .. CardFactory.FilterForCombat(
                MedievalCardPool.InStableOrder(Owner.Character.CardPool.GetUnlockedCards(
                    Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)))
        ];

        Rng rng = Owner.RunState.Rng.CombatCardGeneration;

        //"不同耗能"：按费用分组，取 3 个**不同的**费用组，每组随机抽一张。
        //
        //⚠️ 取组必须**按组内牌数加权**，不能均匀取组：卡池里 5/6/7 费各只有一张牌，
        //均匀取组会让这些"独苗费用"几乎必被选中，抽到该费用就一定是那张牌——玩家报的
        //"冷门费用出现频次极高"就是这个。按牌数加权后，**每张牌被提供到的概率相同**。
        //
        //GroupBy 保持首次出现顺序，而卡池顺序在两台机器上一致；rng 抽取次数固定
        //（每选一组：1 次定组 + 1 次组内），所以随机结果可复现、满足多人 lockstep。
        List<List<CardModel>> groups =
        [
            .. pool.GroupBy(card => card.EnergyCost.GetResolved()).Select(group => group.ToList())
        ];

        List<CardModel> offered = [];

        for (int i = 0; i < OfferedCount && groups.Count > 0; i++)
        {
            int total = groups.Sum(group => group.Count);
            int roll = rng.NextInt(total);

            int groupIndex = groups.Count - 1;   //兜底（下面的累加必然命中）
            int weight = 0;
            for (int j = 0; j < groups.Count; j++)
            {
                weight += groups[j].Count;
                if (roll < weight)
                {
                    groupIndex = j;
                    break;
                }
            }

            List<CardModel> bucket = groups[groupIndex];
            offered.Add(bucket[rng.NextInt(bucket.Count)]);
            groups.RemoveAt(groupIndex);
        }

        if (offered.Count == 0) return;

        List<CardModel> cards = [.. offered.Select(card => combatState.CreateCard(card, Owner))];

        //canSkip：与本体发现一致，三张都不想要时可以放弃（放弃则什么也不发生）。
        if (await CardSelectCmd.FromChooseACardScreen(choiceContext, cards, Owner, canSkip: true)
            is not { } picked)
        {
            return;
        }

        // 生成牌始终获得消耗。
        picked.AddKeyword(CardKeyword.Exhaust);

        await CardPileCmd.AddGeneratedCardToCombat(picked, PileType.Hand, Owner);
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}
