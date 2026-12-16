using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 翻找（Rummage）—— 罕见攻击：1 费，造成 6 点伤害，
/// **随机**将消耗堆中的 2（3）张**非黑色**牌放入手牌。消耗。
///
/// ## 它是消耗堆的"回收"牌（与「复用」正好成对）
/// 「复用」从**弃牌堆**里挑其他颜色的牌（玩家选），本牌从**消耗堆**里捞非黑色的牌（随机）。
/// 盗贼这一套（随机应变/顺手牵羊/一掷千金/翻找）打进来的外来牌大多带消耗，
/// 打完就沉进消耗堆 —— 这张牌把它们捞回来再打一遍，是"外来牌循环"的闭环。
///
/// ## 三条判据
///  · **非黑色** = `card is not ThiefCard`（与「思索」「技巧」同一口径，含无色/工具/状态/诅咒）；
///  · **随机** = `TakeRandom(count, RunState.Rng.CombatCardSelection)`（本体的"随机挑几张"那条流，
///    多人确定性靠它保证）—— 设计稿写的是"随机"，所以**不弹选牌窗**；
///  · **消耗堆** = `PileType.Exhaust.GetPile(Owner)`。
///
/// ⚠️ 打出这张牌时它自己还在 Play 堆里、**还没进消耗堆**，所以不会被自己捞出来（不会自循环）。
/// ⚠️ 自己是攻击牌 → 照常吃预谋倍率、照常清空预谋（没覆写 <see cref="ThiefCard.ClearsPremeditation"/>）。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.113/0.114 本体新增 Models.Cards.Rummage）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-RUMMAGE
// （卡图路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-RUMMAGE")]
public sealed class ThiefRummage : ThiefCard
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public ThiefRummage()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new CardsVar(2)
    ];

    /// <summary>卡面提到「非黑色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is { } target)
        {
            await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target).Execute(choiceContext);
        }

        //消耗堆里的非黑色牌（先 ToList 快照：接下去要在遍历中把牌挪走，别抱着实时视图改集合）。
        List<CardModel> candidates =
        [
            .. PileType.Exhaust.GetPile(Owner).Cards.Where(card => CardUsability.IsNonBlack(card, Owner.Creature))
        ];

        if (candidates.Count == 0) return;

        //"随机 N 张"（不足 N 张就全拿）——设计稿没写"选择"，所以不弹选牌窗。
        List<CardModel> picked = [.. candidates.TakeRandom(DynamicVars.Cards.IntValue, Owner.RunState.Rng.CombatCardSelection)];

        if (picked.Count == 0) return;

        await CardPileCmd.Add(picked, PileType.Hand);
    }

    /// <summary>升级：捞 2 → 3 张（设计稿的 `2（3）`）。伤害固定 6 不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
