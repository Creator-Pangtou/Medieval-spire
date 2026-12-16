using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 冲击（Impact）的层数载体：你打出光环时额外触发几次。
/// 光环牌基类在 OnPlay 里读取本 power 的 Amount，并立即调用对应次数的 TriggerAura。
/// </summary>
public sealed class ImpactPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;
}
