using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 倾心（Enthrall）——2 费能力（稀有）。
/// 升调：你的攻击会使敌人获得 1 层**污染**。
/// 降调：你的攻击会使敌人在**本回合**失去 1 点力量。
///
/// 参考本体储君的「王之凝视」（<c>MonarchsGazePower</c>）——同类结构：挂在玩家身上，
/// 每当自己造成一次强化攻击伤害就朝被打的目标贴一个状态。
///
/// 两半**互斥**（升调要求费用严格高于上一张、降调要求严格低于，不可能同时成立），
/// 所以做成两个独立状态、按触发挂其中一个，而不是一个状态带开关——
/// 没有可变字段，也就没有同步顾虑。
///
/// 「污染」与"本回合失去力量"都是**本体已有**的状态
/// （<c>TaintedPower</c> / <c>MonarchsGazeStrengthDownPower</c>），直接施加即可。
///
/// 升级获得**保留**（设计稿里的 `（保留）`）。
/// </summary>
public sealed class Enthrall : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<TaintedPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public Enthrall()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //升调：费用比上一张牌更高 → 攻击附带污染。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<EnthrallTaintPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        });

        //降调：费用比上一张牌更低 → 攻击让敌人本回合掉力量。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<EnthrallStrengthDownPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：升调 = 攻击上污染；降调 = 攻击掉力量。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword == BardKeywords.Upbeat)
        {
            await PowerCmd.Apply<EnthrallTaintPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            await PowerCmd.Apply<EnthrallStrengthDownPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    /// <summary>升级：获得保留（设计稿里的 `（保留）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
