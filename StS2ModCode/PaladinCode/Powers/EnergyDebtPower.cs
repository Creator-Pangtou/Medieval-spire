using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 紧急防御（Emergency Defense）的能量债：在下个回合开始时，失去等同于层数的能量。
///
/// 挂在本体「下回合获得能量」（<c>EnergyNextTurnPower</c>）同款的
/// <c>AfterEnergyReset</c> 上——能量重置之后再扣，所以「本回合剩余能量」不会抵扣这笔债；
/// 结算完立即自我移除。多个来源可叠加。
/// </summary>
public sealed class EnergyDebtPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player) return;

        await PlayerCmd.LoseEnergy(Amount, player);
        await PowerCmd.Remove(this);
    }
}
