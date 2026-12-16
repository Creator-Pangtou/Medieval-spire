using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 勤学：**本回合你不会获得枯竭。**
///
/// 拦截点：所有 `PowerCmd.Apply&lt;DepletionPower&gt;` 的加层都会先经过
/// `Hook.ModifyPowerAmountReceived`（含透支、其他卡/药水、敌人给你的枯竭）——
/// 本 power 作为战斗钩子监听者，把目标是自己的 `DepletionPower` 加层改成 0。
/// 只拦**正向加层**（负数是失去/衰减，放行）。
///
/// 持续时间：**自己回合结束**时移除（「本回合」口径，照 `AfterSideTurnEnd`）。
/// </summary>
public sealed class DiligencePower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (target != Owner) return false;
        if (canonicalPower is not DepletionPower) return false;
        if (amount <= 0m) return false;

        modifiedAmount = 0m;
        return true;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner)) return;
        await PowerCmd.Remove(this);
    }
}
