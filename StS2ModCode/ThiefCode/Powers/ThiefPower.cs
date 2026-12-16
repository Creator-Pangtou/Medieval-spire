using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 盗贼的 power（能力/状态）基类：自动从 <c>images/powers/</c> 加载图标。
/// buff（如预谋的当前值）与 debuff（如弱点）都继承它。
///
/// 照吟游的 <c>BardPower</c> 建：盗贼树原先没有 <c>Powers/</c> 目录，这是第一个。
/// </summary>
public abstract class ThiefPower : CustomPowerModel
{
    //图标路径：images/powers/{类名小写}.png，缺失时静默回退占位图（见 StringExtensions）。
    public override string CustomPackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".PowerImagePath();
    public override string CustomBigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigPowerImagePath();

    /// <summary>buff 还是 debuff。</summary>
    public abstract override PowerType Type { get; }

    /// <summary>
    /// 堆叠方式。Counter = 重复施加只增层数（预谋当前值、弱点层数都用它）；
    /// Single = 不叠加（纯标记类）。
    /// </summary>
    public abstract override PowerStackType StackType { get; }
}
