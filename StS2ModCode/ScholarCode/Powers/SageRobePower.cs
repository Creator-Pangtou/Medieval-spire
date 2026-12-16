using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 先哲法袍：**枯竭（≥1 层）时，自己受到的伤害降低 25%**。
///
/// · `ModifyDamageMultiplicative` 对"目标是自己"的伤害统一 ×0.75——不做攻击过滤，
///   所以状态牌/自伤等 Unpowered 伤害同样降低；
/// · **不可叠加**（`StackType.Single`）：重复打出只刷新存在性，不会叠到 43.75%。
/// </summary>
public sealed class SageRobePower : ScholarPower
{
    private const decimal DamageMultiplier = 0.75m;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner) return 1m;
        if (Owner.GetPower<DepletionPower>() is not { Amount: > 0 }) return 1m;

        return DamageMultiplier;
    }
}
