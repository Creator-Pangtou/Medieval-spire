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
/// 倾心·降调那半边：你的攻击会让被打的敌人**在本回合内**失去层数点力量。
///
/// 「本回合内」这个语义本体已经有了：<c>MonarchsGazeStrengthDownPower</c>
/// （王之凝视用的那个临时降力量状态，本体「尖啸 PiercingWail」也是同一套），
/// 所以直接施加它，不自己实现临时力量。
///
/// 两半互斥，见 <see cref="EnthrallTaintPower"/> 的说明。
/// </summary>
public sealed class EnthrallStrengthDownPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer != Owner) return;
        if (!props.IsPoweredAttack()) return;
        if (!target.IsAlive) return;

        await PowerCmd.Apply<MonarchsGazeStrengthDownPower>(choiceContext, target, Amount, Owner, null);
    }
}
