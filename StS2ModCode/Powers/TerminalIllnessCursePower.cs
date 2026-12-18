using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 膏肓（debuff，病入膏肓的代价）：每回合开始时，自身获得等同层数（Amount）的疫病。
/// Counter：层数 = 每回合自染的疫病量（固定 1），重复打出叠加。
/// 与 <see cref="TerminalIllnessPower"/>（能量 buff）成对，由病入膏肓卡同时施加。
///
/// ⚠️ 钩子必须用 <see cref="AfterSideTurnStart"/> 而不是 <c>AfterPlayerTurnStart</c>：
/// 「以毒攻毒」会把膏肓反射到敌人身上，而 `AfterPlayerTurnStart` 只对**玩家**发，
/// 敌人永远收不到 → 敌人身上的膏肓不会在其回合开始自染疫病。
/// `AfterSideTurnStart` 玩家/敌人两侧都发，用 participants 判断 owner 是否在本方。
/// </summary>
public sealed class TerminalIllnessCursePower : StS2Power
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        //只在自己的回合开始结算（玩家回合、敌人回合都适用）。
        if (!participants.Contains(Owner)) return;

        //非打出施加的减益：cardSource 必须为 null（否则会挂起等 AfterCardPlayed）。
        CombatFlourish.PulseHeart(Owner,true);
        await PowerCmd.Apply<PlaguePower>(new ThrowingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }
}
