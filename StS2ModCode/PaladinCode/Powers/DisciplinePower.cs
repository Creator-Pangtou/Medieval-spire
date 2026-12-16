using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 戒律（Discipline）的状态载体：**层数 = 一回合内允许失去的生命值上限**（20 / 升级 15）。
///
/// 实现照本体遗物「律动残余」（BeatingRemnant）：
///   · <c>ModifyHpLostAfterOsty</c> 把每次 HP 损失截到「上限 − 本回合已失去」；
///   · <c>AfterDamageReceived</c> 累计本回合已失去的 `UnblockedDamage`；
///   · <c>BeforeSideTurnStart</c>（你的这一侧）清零。
///
/// 不叠加：`TryModifyPowerAmountReceived` 让最终层数 = min(当前, 新值)。
/// 所以升级版（15）覆盖原版（20），原版不会把升级版改回 20；重复打同一版本也不变大。
/// </summary>
public sealed class DisciplinePower : PaladinPower
{
    private decimal _hpLostThisTurn;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHpLostAfterOsty(
        Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner) return amount;
        return ApplyToHpLoss(amount);
    }

    /// <summary>
    /// 「每次 HP 损失截到 上限 − 本回合已失去」的唯一计算点。0.111–0.114 走上面的覆写；
    /// 0.115+ 钩子签名变化导致覆写失配，由
    /// <see cref="StS2Mod.StS2ModCode.Patches.HpLossAfterOstyCompatPatch"/> 调同一方法。
    /// </summary>
    internal decimal ApplyToHpLoss(decimal amount)
    {
        if (!CombatManager.Instance.IsInProgress) return amount;

        // 上限减已失去，最低 0：计数若因其他路径略微超出，也不能出现"负伤害"（会变成回血）。
        return Math.Max(0m, Math.Min(amount, Amount - _hpLostThisTurn));
    }

    public override Task AfterModifyingHpLostAfterOsty()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (!CombatManager.Instance.IsInProgress) return Task.CompletedTask;
        if (target != Owner) return Task.CompletedTask;

        _hpLostThisTurn += result.UnblockedDamage;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
        {
            _hpLostThisTurn = 0m;
        }

        return Task.CompletedTask;
    }

    /// <summary>不叠加：最终层数 = min(当前层数, 本次施加值)。</summary>
    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (target != Owner) return false;
        if (canonicalPower.Id != Id) return false;

        // 升到 min 需要的增量：20 → 15 时是 -5；15 → 20 时是 0（不改）。
        modifiedAmount = Math.Min(Amount, amount) - Amount;
        return true;
    }
}
