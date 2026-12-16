using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 尖刺铠甲的可见叠层 power：每次**实际**失去生命值时，
/// 按本 power 层数扣减 <see cref="ThornsPower"/>。
///
/// - 可见、<see cref="PowerStackType.Counter"/>：每打出一次尖刺铠甲叠 1 层；
/// - 荆棘归零后**不移除本 power**（作者要求），之后重新获得荆棘仍会按层数扣；
/// - 完全格挡不会触发 <see cref="AfterCurrentHpChanged"/>，所以不掉血就不扣。
/// </summary>
public sealed class SpikedArmorPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Owner || delta >= 0) return;
        if (Owner.GetPower<ThornsPower>() is not { } thorns) return;

        int loss = Math.Min(Amount, thorns.Amount);
        if (loss <= 0) return;

        await PowerCmd.ModifyAmount(
            new ThrowingPlayerChoiceContext(), thorns, -loss, Owner, null);
    }
}
