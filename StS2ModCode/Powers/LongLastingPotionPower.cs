using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 长效药（Long-Lasting Potion）：自身的再生将不会衰减。
/// 机制：TryModifyPowerAmountReceived 拦截对自身再生（Regen）的负数变化量
/// （再生衰减 = 回合结束 PowerCmd.Decrement(-1)，走同一 hook，参考 Artifact 的拦截模式），
/// 把 -1 改为 0；正向获得再生不受影响。
/// </summary>
public sealed class LongLastingPotionPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        //只拦截施加到自己身上的再生衰减（负 offset）；其余放行。
        if (target != Owner || canonicalPower is not RegenPower || amount >= 0m)
        {
            modifiedAmount = amount;
            return false;
        }

        modifiedAmount = 0m;
        return true;
    }
}
