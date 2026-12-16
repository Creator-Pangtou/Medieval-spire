using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 倾心·升调那半边：你的攻击会让被打的敌人获得层数层**污染**。
///
/// 「污染」是本体已有的状态（<c>TaintedPower</c>，中文名就写作「污染」）——
/// 中招的敌人被**强化攻击**打中时多受 Amount 点伤害，敌人回合结束时自己消失。
/// 所以这里不需要自己造状态，照着本体「王之凝视」（<c>MonarchsGazePower</c>）的钩子写就行。
///
/// 升调与降调两半是**互斥**的（费用严格大于 / 严格小于上一张，不可能同时成立），
/// 所以做成两个状态各自成立，而不是一个状态带开关——没有可变字段，也就没有同步顾虑。
/// 打出时由卡片按 <c>IsUpbeat</c> / <c>IsDownbeat</c> 决定挂哪一个。
/// </summary>
public sealed class EnthrallTaintPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer != Owner) return;
        if (!props.IsPoweredAttack()) return;
        if (!target.IsAlive) return;

        await PowerCmd.Apply<TaintedPower>(choiceContext, target, Amount, Owner, null);
    }
}
