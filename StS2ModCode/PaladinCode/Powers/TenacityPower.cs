using System;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 韧性（Tenacity）：**失去生命值时，少失去层数点**（参考本体遗物「钨合金棍」）。
///
/// 实现照抄 <c>TungstenRod</c> 的 <c>ModifyHpLostAfterOsty</c>：
/// 在 HP 真正扣除前把 amount 减去层数，最低 0。它作用于**所有** HP 损失
/// （敌人攻击、中毒、自伤……），与设计稿"失去生命值时"一致。
///
/// 层数本身不会消耗——这是"护甲式"的常驻减伤，不是一次性护盾。
/// 「坚定打击」给的"本回合韧性"由 <see cref="TemporaryTenacityPower"/> 借条承载，
/// 回合末从本 power 上扣回。
/// </summary>
public sealed class TenacityPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHpLostAfterOsty(
        Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner) return amount;
        return ApplyToHpLoss(amount);
    }

    /// <summary>
    /// 「HP 损失 − 层数」的唯一计算点。0.111–0.114 走上面的覆写；0.115+ 钩子签名变化导致覆写失配，
    /// 由 <see cref="StS2Mod.StS2ModCode.Patches.HpLossAfterOstyCompatPatch"/> 调同一方法。
    /// </summary>
    internal decimal ApplyToHpLoss(decimal amount) => Math.Max(0m, amount - Amount);
}
