using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 「下回合开始时少抽 1 张牌」（禁忌知识的代价）：层数 = 少抽的张数，可叠加。
///
/// 生命周期只有**一次抽牌**：`ModifyHandDraw` 在自己的回合抽牌时扣数量，
/// 随后 `AfterSideTurnStart`（抽牌之后才触发）把整条 power 移除。
/// 打出它的那一回合不会立刻生效（当回合早已抽完），所以正好覆盖"下回合"。
/// </summary>
public sealed class ReduceHandDrawPower : ScholarPower
{
    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>每回合少抽的牌数 = 层数（最低 0 张）。</summary>
    public override decimal ModifyHandDraw(Player player, decimal count)
        => player == Owner.Player ? Math.Max(0m, count - Amount) : count;

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}
