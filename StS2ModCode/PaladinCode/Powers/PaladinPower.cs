using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 圣骑士的 power（能力/状态）基类：自动从 <c>images/powers/</c> 加载图标。
/// buff（如荣耀当前值）与 debuff 都继承它。
///
/// 图标路径由 <c>Id.Entry</c> 推导：类名 <c>GloryPower</c> → <c>glory_power.png</c>，
/// 所以**改名必须同步改图名**（本工程的通用纪律）。
/// </summary>
public abstract class PaladinPower : CustomPowerModel
{
    public override string CustomPackedIconPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".PowerImagePath();

    public override string CustomBigIconPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigPowerImagePath();

    /// <summary>buff 还是 debuff。</summary>
    public abstract override PowerType Type { get; }

    /// <summary>
    /// 堆叠方式。Counter = 重复施加只增层数（荣耀当前值用它）；Single = 不叠加（纯标记类）。
    /// </summary>
    public abstract override PowerStackType StackType { get; }
}
