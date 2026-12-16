using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 反拍（Offbeat）——0 费技能（普通）。
/// 所有敌人**本回合**失去 2 点力量。升调：所有敌人失去 11（15）点生命值。
///
/// 「本回合失去力量」走 <see cref="OffbeatStrengthDown"/>（原版尖啸同款的
/// TemporaryStrengthPower 机制），回合结束自动恢复；层数固定 2、不随升级变化，
/// 升级只把"失去生命值"从 11 抬到 15。
///
/// ⚠️ **升调那 11（15）点是"失去生命值"，不是攻击伤害**——这是一张技能牌，
/// 走攻击伤害会带上力量/活力/易伤加成、被格挡吃掉、还会触发荆棘与活力消耗那一整套
/// 攻击钩子，与"技能牌扣血"的定位不符。这里用 <c>DamageProps.cardHpLoss</c>：
/// <code>
/// public const ValueProp cardHpLoss = ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move;
/// </code>
/// 语义（引擎枚举注释原文）：<c>Unblockable</c> = 像中毒那样的掉血、<c>Unpowered</c> = 不吃增减益、
/// <c>Move</c> = 记作"牌的动作"。本体卡牌的"失去 X 点生命值"用的就是这组 props
/// （<c>DamageProps.cardHpLoss</c> 的注释也写明 "HP loss from a card"）。
///
/// 用的是 <c>CreatureCmd.Damage(ctx, IEnumerable&lt;Creature&gt;, decimal, ValueProp, Creature)</c>
/// 这个 5 参重载——它在 0.107 与 0.111 两个分支**签名完全一致**，所以本文件不需要 <c>#if BETA</c>,
/// 两棵树保持同构（对比：6/7 参那两版在 beta 多了 <c>CardPlay?</c>，各卡得分开写）。
///
/// 卡面数字走 <see cref="DamageVar"/>（描述里是 <c>!D!</c>），所以升级后卡面直接显示 15。
/// </summary>
public sealed class Offbeat : BardCard
{
    /// <summary>本回合减力层数（固定 2，设计稿里没有括号 = 不随升级变化）。</summary>
    private const decimal StrengthLoss = 2m;

    /// <summary>减力数值的占位符键（描述里写 {StrengthLoss}，与代码单一来源）。</summary>
    private const string StrengthKey = "StrengthLoss";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Upbeat];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        //HP 损失用的也是 DamageVar，只是 props 不同——这样卡面能显示数字、升级也能预览。
        new DamageVar(11m, DamageProps.cardHpLoss),
        new DynamicVar(StrengthKey, StrengthLoss)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public Offbeat()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        //本回合减力：给所有敌人挂临时负力量，回合末自动恢复。
        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<OffbeatStrengthDown>(choiceContext, enemy,
                DynamicVars[StrengthKey].BaseValue, Owner.Creature, this);
        }

        //升调：所有敌人失去生命值（不是攻击伤害，见类注释）。合奏形态下会多结算几次。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await CreatureCmd.Damage(choiceContext, combatState.HittableEnemies,
                DynamicVars.Damage.BaseValue, DamageProps.cardHpLoss, Owner.Creature);
        });
    }

    /// <summary>滑弦强制触发：升调 = 所有敌人失去生命值。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Upbeat) return;
        if (CombatState is not { } combatState) return;

        await CreatureCmd.Damage(choiceContext, combatState.HittableEnemies,
            DynamicVars.Damage.BaseValue, DamageProps.cardHpLoss, Owner.Creature);
    }

    /// <summary>升级：失去生命值 11 → 15（减力层数不变）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
