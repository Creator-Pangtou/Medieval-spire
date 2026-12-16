using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 撑住（Stand Firm）的层数载体：完全抵挡住敌人的攻击时，获得力量。
///
/// 判据照起始遗物「十字吊坠」（设计稿：直接使用获得荣耀的口径）：
/// <c>target == Owner</c>、敌人打出的攻击（<c>props.IsPoweredAttack()</c> 且 dealer 在对面）、
/// <c>result.UnblockedDamage == 0</c>（被韧性减到 0 也算）。多段攻击每段各判一次。
///
/// <see cref="PowerStackType.Counter"/>：每打出一次「撑住」叠 1 层，
/// 每次完全抵挡按**层数**获得力量（2 层 = 每次 +2）。
/// </summary>
public sealed class StandFirmPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner) return;
        if (!props.IsPoweredAttack()) return;
        if (dealer == null || dealer.Side == Owner.Side) return;
        if (result.UnblockedDamage > 0) return;

        await PowerCmd.Apply<StrengthPower>(
            choiceContext, Owner, Amount, Owner, null);
    }
}
