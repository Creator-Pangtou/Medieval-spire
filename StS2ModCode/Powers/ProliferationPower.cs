using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 增生：自身有易伤时，攻击伤害提高 Amount%（25 基础 / 50 升级）；
/// 自身有虚弱时，获得的格挡提高同样百分比。
/// 层数即百分比（Counter 堆叠，状态栏显示 25/50；重复打出叠加）；
/// PowerModel.Amount 是 int（不能存小数倍率），倍率在钩子内换算（1 + Amount/100）。
/// 参考战士“残酷”（Cruelty 的条件倍率）与猎手“追踪”（Tracking 的 ModifyDamageMultiplicative）组合实现。
/// </summary>
public sealed class ProliferationPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    //我（拥有此 power 者）造成的攻击伤害：自身有易伤 → 乘 (1 + Amount/100)。
    //0.111 伤害钩子新增 CardPlay 形参(与 ModifyBlockMultiplicative 对齐)。
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal damage, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack()) return 1m;
        if (!Owner.HasPower<VulnerablePower>()) return 1m;
        return 1m + Amount / 100m;
    }

    //我获得的格挡：自身有虚弱 → 乘 (1 + Amount/100)。
    public override decimal ModifyBlockMultiplicative(Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner) return 1m;
        if (!Owner.HasPower<WeakPower>()) return 1m;
        return 1m + Amount / 100m;
    }
}
