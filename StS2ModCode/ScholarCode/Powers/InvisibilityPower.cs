using System.Collections.Generic;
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
/// 隐身术：**一回合内，自己受到的伤害降低 N 点**（N = 层数，多次打出叠加）。
///
/// · 用 `ModifyDamageAdditive` 返回负数——引擎的 `Hook.ModifyDamage` 末尾统一
///   `Math.Max(0, ...)`，不会出现负伤害；**不做攻击过滤**，所以：
///   敌方意图显示会同步降低（意图预览走同一个钩子），状态牌（灼烧/凋萎）等
///   Unpowered 伤害也一样吃减伤（2026-11-29 设计稿注释）；
/// · 撤退时机照「临时智慧」：`BeforeSideTurnStart`（自己的回合开始前移除），
///   这样减伤能撑过紧接着的敌方回合，而不是在自己回合结束时就消失。
/// </summary>
public sealed class InvisibilityPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner) return 0m;
        if (Amount <= 0) return 0m;

        return -Amount;
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner)) return;

        Flash();
        await PowerCmd.Remove(this);
    }
}
