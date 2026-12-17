using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

using MedievalSpire.CardEffects;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 飞盾（Shield Toss）——普通攻击：1 费。
/// 造成等同于你**当前格挡值**的伤害，**不消耗格挡**
/// （照本体「强力撞击」BodySlam：自己留下格挡，只把格挡值当伤害基数）。
/// · **未升级**：对**随机一个敌人**造成伤害（`TargetType.RandomEnemy`，执行时才随机选目标）；
/// · **升级后**：对**所有敌人**造成伤害，**费用不变**（仍为 1 费）——2026-12-13 作者口径。
///
/// 伤害用 <see cref="CalculatedDamageVar"/> 现算（照 BodySlam）：
/// 合计 = 0 + 1 × 当前格挡；卡面 `{CalculatedDamage:diff()}` 随格挡实时刷新，
/// 战斗中还会按本体惯例在描述末尾补一行「（造成 X 点伤害）」。
/// 典范模型（图鉴等）取 Owner 会抛 CanonicalModelException，返回 0。
/// </summary>
public sealed class ShieldToss : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) => card.IsCanonical ? 0m : card.Owner.Creature.Block)
    ];

    /// <summary>
    /// 基础：随机一个敌人；升级后：所有敌人。
    /// 升级改变的是目标，**费用保持 1 费不变**（2026-12-13 作者口径）。
    /// 克隆出来的升级副本 `IsUpgraded` 为 true，属性随之切换（照「告诫」Admonition 的写法）。
    /// </summary>
    public override TargetType TargetType
        => IsUpgraded ? TargetType.AllEnemies : TargetType.RandomEnemy;

    public ShieldToss()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.RandomEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //未升级：随机一个敌人；升级：所有敌人。
        //⚠️ `TargetType.RandomEnemy` 的牌**不能读 `cardPlay.Target`**（随机目标在执行时才挑，
        //   那里永远是 null——九面骰 2026-10-10 实机栽过）；改走 `TargetingRandomOpponents`：
        //   每次命中经 Rng.CombatTargets 随机选一个存活敌人（多人两端同一条流，结果一致）。
        await (IsUpgraded
                ? Attack(DynamicVars.CalculatedDamage, cardPlay).TargetingAllOpponents(combatState)
                : Attack(DynamicVars.CalculatedDamage, cardPlay).TargetingRandomOpponents(combatState))
            .Volley(Motif.Shield, Owner.Creature.Block)
            .Execute(choiceContext);
    }

    //升级不再改数值（费用保持 1 费）；「随机敌人 → 所有敌人」由上面的 TargetType 切换表达，
    //所以不需要覆写 OnUpgrade。
}
