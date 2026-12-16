using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 保有余地（Keep Reserve）的层数载体：每层回合开始 +1 能量；回合结束若没有剩余能量，
/// 失去 3×层数 点生命值。
///
/// 掉血走 <see cref="DamageProps.nonCardHpLoss"/>（不可格挡 / 不吃增伤，power 来源），
/// 奖励"留一手能量"：只要回合结束还剩至少 1 点能量就不掉血（层数再多也是看有没有剩）。
/// </summary>
public sealed class KeepReservePower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HpLoss", 3m)
    ];

    /// <summary>
    /// 把 <c>HpLoss</c> 也塞进"dumb"描述（`GetDumbHoverTip` 只补 Amount，不补 DynamicVars），
    /// 这样任何 hover 路径都能解析 `{HpLoss}`。
    /// </summary>
    public override LocString Description
    {
        get
        {
            LocString description = base.Description;
            DynamicVars.AddTo(description);
            description.Add("Amount", Amount);
            return description;
        }
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshValues();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this)
        {
            RefreshValues();
        }

        return Task.CompletedTask;
    }

    /// <summary>描述里的数值 = 每层 3 点生命值（层数通过 {Amount} 单独显示）。</summary>
    private void RefreshValues()
        => DynamicVars["HpLoss"].BaseValue = 3m * Amount;

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        await PlayerCmd.GainEnergy(Amount, player);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;
        if (Owner.Player?.PlayerCombatState is not { } state) return;
        if (state.Energy > 0) return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext, Owner, DynamicVars["HpLoss"].BaseValue,
            DamageProps.nonCardHpLoss, Owner);
    }
}
