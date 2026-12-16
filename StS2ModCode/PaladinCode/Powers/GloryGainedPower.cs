using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// **本场战斗中获得过的荣耀总层数**（只累计实际获得的正向层数，隐藏）。
///
/// 由 <see cref="Utils.GloryHelper.AddAsync"/> 在实际获得荣耀时累加；
/// 荣耀满层时的正向获得不增加层数（也不会记账）。
/// 战斗结束随其他 power 一起清除。
/// </summary>
public sealed class GloryGainedPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override bool IsVisibleInternal => false;
}
