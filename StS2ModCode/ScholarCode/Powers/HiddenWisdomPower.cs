using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>旧版拓展包兼容入口。主模组不再向此能力写入层数。</summary>
public sealed class HiddenWisdomPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override bool IsVisibleInternal => false;

    public override string CustomPackedIconPath =>
        "hidden_wisdom_power.png".PowerImagePath();

    public override string CustomBigIconPath =>
        "hidden_wisdom_power.png".BigPowerImagePath();
}
