using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「本场战斗打出过预谋牌」的**纯标记**（层数恒为 1，从不变化）。
///
/// 存在的唯一理由：**层数归零的 power 会被引擎移除**
/// （`PowerModel.ShouldRemoveDueToAmount()`，不可覆写：非负 power 在 `Amount &lt;= 0` 时移除），
/// 而 <see cref="PremeditationPower"/> 打出攻击后会清空归零、随即消失。
/// 于是"预谋槽是否已经现身"这件事**不能**靠"预谋 power 还在不在"来判断 ——
/// 那会导致非盗贼角色打出一发攻击后槽又消失，与"本场战斗内常驻"的设计不符。
///
/// 所以揭示状态单独用一个恒为 1 层的标记 power 承载：它在**任何预谋卡被打出时**挂上
/// （见 <c>Premeditation.GainAsync</c>），随战斗结束自动回收。
/// </summary>
public sealed class PremeditationRevealPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>不画 power 图标 —— 它是纯内部状态。</summary>
    protected override bool IsVisibleInternal => false;
}
