using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 变形术（Polymorph）：挂在**敌人**身上的减益——它造成的攻击伤害**每段**被压到 1。
///
/// 实现走 `ModifyDamageCap`（本体无形体的同一条伤害上限通道）：
///   · 只在 `dealer == Owner` 且 `props.IsPoweredAttack()`（攻击伤害）时返回 1，
///     所以不影响敌人受到的伤害、也不影响非攻击伤害；
///   · **不影响段数**：多段攻击每段各判一次，3×6 变成 3×1（设计稿口径）；
///   · 意图上显示的数字也走同一条 Hook.ModifyDamage（AttackIntent.GetSingleDamage），
///     所以挂上之后敌人头顶的意图伤害会立刻显示为 1。
///
/// 生命周期：该敌人行动回合结束（`AfterSideTurnEnd`，participants 含自己）时自动移除，
/// 正好覆盖当前这一次攻击意图。
/// </summary>
public sealed class PolymorphPower : ScholarPower
{
    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageCap(
        Creature? target, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner) return decimal.MaxValue;
        if (!props.IsPoweredAttack()) return decimal.MaxValue;
        return 1m;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;

        Flash();
        await PowerCmd.Remove(this);
    }
}
