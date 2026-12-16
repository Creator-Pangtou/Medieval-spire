using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 茁壮成长（Thriving Growth）的 power：**每回合第一次给予自身减益时，获得 Amount 层再生**。
///
/// 判据（2026-12-02 作者口径「你每回合第一次给予自身减益」）：
///  · 目标是自己（<c>power.Owner == Owner</c>）、施加者也是自己（<c>applier == Owner</c>）——
///    敌人给你上的减益不算；
///  · 只认加层（<see cref="PowerExtensions.IsDebuffAmount"/>），排除临时型（wrapper + 内层会双计）；
///  · 每回合只触发一次，用 `PlayerCombatState.TurnNumber` 记账（照魔力花，多人同步稳定值）。
/// 再生是增益，不会递归触发本 power。
/// </summary>
public sealed class ThrivingGrowthPower : StS2Power
{
    private int _lastTriggerTurn = -1;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power.Owner != Owner) return;
        if (applier != Owner) return;
        if (!power.IsDebuffAmount(amount)) return;
        if (power is ITemporaryPower) return;

        int turn = Owner.Player?.PlayerCombatState?.TurnNumber ?? -1;
        if (turn < 0 || turn == _lastTriggerTurn) return;

        _lastTriggerTurn = turn;
        Flash();
        await PowerCmd.Apply<RegenPower>(choiceContext, Owner, Amount, Owner, null);
    }
}
