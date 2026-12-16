using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 法力潮汐（Mana Tide）：**每当你获得枯竭时，获得 1 点能量**（层数 = 每次获得的能量）。
///
/// 触发点用 `BeforePowerAmountChanged`（**修改前**的原始层数）：
/// 枯竭的首次施加（PowerCmd.Apply）与叠层（PowerCmd.ModifyAmount）都走这个钩子。
/// 用的是**修改前**的加层意图：哪怕之后有减层效果把实际层数压到 0，
/// 这次"获得枯竭"依然算数、依然触发能量。
///
/// 只认**加层**（amount &gt; 0）且目标是自己；一次加 N 层算"获得一次"，
/// 获得 **层数点**能量（多张法力潮汐叠层 → 每次获得更多，显示与实际一致）。
/// 本卡自己是法术：透支产生的枯竭会在能力生效之后结算，所以自己触发也会获得能量。
/// </summary>
public sealed class ManaTidePower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforePowerAmountChanged(
        PowerModel power, decimal amount, Creature target, Creature? applier, CardModel? cardSource)
    {
        if (power is not DepletionPower) return;
        if (target != Owner) return;
        if (amount <= 0m) return;
        if (Owner.Player is not { } player) return;

        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
    }
}
