using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「本场战斗内提升预谋上限」的载体（层数 = 额外槽位数）。
///
/// 用户定的两条上限来源里，**遗物那条走 <c>IPremeditationModifier</c>**（整场游戏有效），
/// **卡牌那条走这个 power**（一场战斗内有效）——因为 power 属于战斗状态，随战斗重建/回收，
/// 天然每场战斗重置，且多人自动同步。
///
/// 目前还没有卡用它（第一张预谋卡「谋划」是加当前值不是加上限）；
/// 将来做"本场战斗预谋上限 +1"的卡时，`PowerCmd.Apply&lt;PremeditationSlotsPower&gt;(...)` 即可，
/// <c>Premeditation.Max</c> 已经会把它算进去，不用改解析器。
/// </summary>
public sealed class PremeditationSlotsPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>不画 power 图标 —— 变化会直接反映在头顶那条槽的格数上。</summary>
    protected override bool IsVisibleInternal => false;
}
