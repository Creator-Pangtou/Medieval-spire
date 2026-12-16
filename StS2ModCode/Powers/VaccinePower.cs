using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 疫苗：每当自身获得疫病时，转而获得等同 Amount 的力量和敏捷（疫病本身被完全取代）。
/// 机制：TryModifyPowerAmountReceived 把疫病施加量改为 0（0 层 Apply 被游戏跳过），
/// 再由 AfterModifyingPowerAmountReceived 在每次“获得疫病事件”中给予力量+敏捷。
/// </summary>
public sealed class VaccinePower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        //只拦截施加到自己身上的疫病；其余一律放行。
        if (target != Owner || canonicalPower is not PlaguePower)
        {
            modifiedAmount = amount;
            return false;
        }

        //疫病完全取消（0 层施加会被 ApplyInternal 跳过），随后在 AfterModifying 里换成力量/敏捷。
        modifiedAmount = 0m;
        return true;
    }

    public override async Task AfterModifyingPowerAmountReceived(PowerModel power)
    {
        //该钩子只在“本次施加被本实例修改过”时调用，等价于一次疫病获得事件。
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Owner, Amount, Owner, null);
        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }
}
