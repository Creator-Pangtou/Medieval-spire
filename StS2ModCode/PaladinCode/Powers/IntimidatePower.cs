using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 威严（Intimidate）的状态载体。
///
/// 生命值比较发生在**每次攻击伤害结算时**（当前生命值，不看最大生命值）：
///   · 自己打生命值更**高**的敌人 → 攻击伤害 ×(1 + Amount/100)；
///   · 生命值更**低**的敌人打自己 → 受到的攻击伤害 ×max(0, 1 - Amount/100)。
/// `Amount` 是可见层数：每张威严 +25（升级后 +50），可叠加。
/// 只作用于攻击伤害（`props.IsPoweredAttack()`），光环/毒等非攻击伤害不吃。
/// 同 HP 不触发；对盟友/其他玩家不触发。
/// </summary>
public sealed class IntimidatePower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    // ⚠️ 0.111 的伤害钩子多第 6 参 CardPlay?；判断逻辑完全一样，只在签名处分叉。
#if BETA
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => Multiplier(target, dealer, cardSource, props);
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => Multiplier(target, dealer, cardSource, props);
#endif

    private decimal Multiplier(Creature? target, Creature? dealer, CardModel? cardSource, ValueProp props)
    {
        if (Amount <= 0) return 1m;
        if (target == null || !target.IsAlive) return 1m;

        // 只认攻击伤害；光环、毒等非攻击伤害不参与。
        if (!props.IsPoweredAttack()) return 1m;

        // 自己打生命值更高的敌人 → 增伤。预览时 dealer 可能为空，cardSource 能认出自己的牌。
        bool fromOwner = dealer == Owner
                         || (dealer == null && cardSource?.Owner?.Creature == Owner);
        if (fromOwner)
        {
            if (target.Side != Owner.Side && target.CurrentHp > Owner.CurrentHp)
                return 1m + Amount / 100m;
            return 1m;
        }

        // 生命值更低的敌人打自己 → 减伤；可叠加到 100% 以上时保底 0 伤害。
        if (target == Owner && dealer != null
            && dealer.Side != Owner.Side && dealer.CurrentHp < Owner.CurrentHp)
            return Math.Max(0m, 1m - Amount / 100m);

        return 1m;
    }
}
