using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 物尽其用（Waste Not）—— 罕见技能：1 费，**失去所有预谋值，将等量工具放入手牌**（升级后给的是
/// **已升级的**工具）。**消耗**。
///
/// ## 它是"预谋的出口"
/// 预谋的常规终点是打出一张攻击牌（清空换伤害）；这张牌给了另一个出口：
/// 把攒着的预谋**换成资源**（等量工具），适合"这回合打不出攻击牌、但想让预谋别白攒"的局面。
/// 上限越高（目光长远/遗物）换到的工具越多。
///
/// ## ⚠️ 「先读后扣」是设计稿点名的一条
/// 设计稿的括号写着"注意在打出精心谋划的情况下，这张牌仍可以正确给予工具牌，本质是读取当前的预谋值" ——
/// 两件事都靠 <see cref="Premeditation.SpendAllAsync"/>：
///  1. **工具数量 = 扣减之前读到的当前值**（不是"扣掉了多少" —— 冻结期间一点都不会扣）；
///  2. **冻结期间不扣预谋**（"一回合内预谋值不会发生变化"是全局规则，与攻击牌清空同一道闸）。
/// 所以「精心谋划 + 物尽其用」= 白拿等量工具且预谋原样留着 —— 这是两道规则叠加的自然结果，不是 bug。
///
/// ## 工具怎么给
/// 走 <see cref="ThiefTool.CreateRandomToolInHand"/>（「备用工具」那条路）：**按档次加权**随机
/// （普通 4 / 罕见 2 / 稀有 1，权重表在 <see cref="ThiefTool"/> 里），随机流用
/// `RunState.Rng.CombatCardGeneration` 保证多人一致；升级后 `upgraded: true` → 给已升级的工具
/// （与「神奇背包」同口径）。一件一件地给，每件各消耗一次随机数。
/// </summary>
public sealed class WasteNot : ThiefCard
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public WasteNot()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「预谋」和「工具」两个术语 → 两条 hover 都得手挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PremeditationTip,
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //整叠花掉，拿到"花之前有多少点"（读取与扣减的先后由它保证，见类注释）。
        int points = await Premeditation.SpendAllAsync(choiceContext, Owner);
        if (points <= 0) return;

        for (int i = 0; i < points; i++)
        {
            await ThiefTool.CreateRandomToolInHand(Owner, combatState, upgraded: IsUpgraded);
        }
    }
}
