using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 光环增幅的状态载体：**光环额外持续的回合数**（可见，Counter，可叠加）。
///
/// 打出「光环增幅」时叠 1 层，并把光环堆里**已有**光环的剩余回合立刻 +1；
/// 之后打出的光环初始持续回合数 = 2 + 本 power 的层数（打出那一次不算在持续回合里）。
/// 由 <see cref="Cards.AuraAmplification"/> 施加，<see cref="Aura.PaladinAuraCard.OnPlay"/>
/// 与 <see cref="Powers.AuraManagerPower"/>（通用光环）读取 <see cref="BonusTurns"/>。
/// </summary>
public sealed class AuraAmplificationPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>当前光环额外持续的回合数（没有这个 power 时为 0）。</summary>
    public static int BonusTurns(Creature owner)
        => owner.GetPower<AuraAmplificationPower>()?.Amount ?? 0;
}
