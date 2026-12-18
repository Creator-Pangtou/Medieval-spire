using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 加倍奉还（Double Return）的载体：把**格挡住的伤害双倍**返还给攻击者。
///
/// 照本体储君的 <c>ReflectPower</c>（「倒映」）实现，只有倍率不同（倒映 1 倍、本卡 2 倍）：
///   · 判定：<c>target == Owner</c> + <c>BlockedDamage &gt; 0</c> + 敌人攻击（<c>props.IsPoweredAttack()</c>）
///     + dealer 存在；多段攻击每段分别结算（每段各返还一次）。
///   · 返还走 <see cref="ValueProp.Unpowered"/>（不吃力量/易伤等修正），dealer 已死时引擎自动 no-op。
///   · 持续到**自己下个回合开始**：`AfterSideTurnStart` 里属于自己阵营时层数 -1 并移除。
///     因此它能在敌方回合挡住攻击并即时返还，与卡面「在一回合内」一致。
///
/// <see cref="PowerStackType.Counter"/> 与倒映相同：**层数不参与结算**——无论叠几层，
/// 每次受击都只返还一次（层数只是重复施加时显示的数字）。
/// </summary>
public sealed class DoubleReturnPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner) return;
        if (result.BlockedDamage <= 0) return;
        if (!props.IsPoweredAttack()) return;
        if (dealer == null) return;

        decimal reflected = result.BlockedDamage * 2m;
        await CombatFlourish.Cast(Motif.Rebound, Owner, dealer, (int)result.BlockedDamage);
#if BETA
        await CreatureCmd.Damage(
            choiceContext, dealer, reflected, ValueProp.Unpowered, Owner, null, null);
#else
        await CreatureCmd.Damage(
            choiceContext, dealer, reflected, ValueProp.Unpowered, Owner, null);
#endif
    }

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Decrement(this);
        }
    }
}
