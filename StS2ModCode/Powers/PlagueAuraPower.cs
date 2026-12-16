using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 疫病护体：本回合每次受到攻击，攻击者获得等同层数的疫病。
/// </summary>
public sealed class PlagueAuraPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        MedievalSpire.CardEffects.CyanPlague.Entry.Ward(this);
        return base.AfterApplied(applier, cardSource);
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        MedievalSpire.CardEffects.CyanPlague.Entry.Counter(this, target, dealer, props);
        if (target != Owner || dealer == null || !props.IsPoweredAttack()) return;

        await PowerCmd.Apply<PlaguePower>(choiceContext, dealer, Amount, Owner, cardSource);
    }

    /// <summary>
    /// 与本回合持续时间（原版火焰屏障 FlameBarrierPower 同款）：结束的回合不是自己这一侧时移除。
    /// 玩家打出后：玩家回合结束不移除（敌人攻击发生在之后的敌人回合），
    /// 敌人回合结束（Owner.Side != Enemy side）→ 移除。
    /// </summary>
    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (Owner.Side != side)
        {
            await PowerCmd.Remove(this);
        }
    }
}