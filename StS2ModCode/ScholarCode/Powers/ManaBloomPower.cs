using System;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 魔力花（Mana Bloom）：**每回合第一次获得枯竭时，少获得 1 层**（层数 = 少获得的层数）。
///
/// 拦截点 = `TryModifyPowerAmountReceived`（施加到己方的枯竭在**入体前**改小）：
///   · 只认目标为自己的 <see cref="DepletionPower"/>、且是加层（amount &gt; 0）；
///   · 每回合只生效一次，用 `PlayerCombatState.TurnNumber` 记账（多人同步的稳定值）；
///   · 层数 N 叠起来 = 第一次加层少 N 层；减到 0 也照样算"这回合用过了"。
///
/// 与「法力潮汐」的先后：潮汐看 `BeforePowerAmountChanged`（修改前的加层意图），
/// 即使这里把实际层数压到 0，潮汐照样发能量——两张牌都按"获得过枯竭"算
/// （见 <see cref="ManaTidePower"/> 注释）。
/// </summary>
public sealed class ManaBloomPower : ScholarPower
{
    private int _lastReducedTurn = -1;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;

        if (amount <= 0m) return false;
        if (canonicalPower is not DepletionPower) return false;
        if (target != Owner) return false;

        int turn = Owner.Player?.PlayerCombatState?.TurnNumber ?? -1;
        if (turn < 0 || turn == _lastReducedTurn) return false;

        int stacks = Math.Max(1, Amount);
        decimal reduced = Math.Max(0m, amount - stacks);
        if (reduced == amount) return false;

        _lastReducedTurn = turn;
        modifiedAmount = reduced;

        Flash();
        return true;
    }
}
