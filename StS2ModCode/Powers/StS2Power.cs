using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 模组的 power（能力/状态）基类：自动从 StS2Mod/images/powers/ 加载图标。
/// debuff（如中毒、脆弱）和 buff（如力量、活力）都继承它。
/// </summary>
public abstract class StS2Power : CustomPowerModel
{
    //图标路径：images/powers/{名字小写}.png，缺失时回退占位图（见 StringExtensions）。
    public override string CustomPackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".PowerImagePath();
    public override string CustomBigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigPowerImagePath();

    /// <summary>buff 还是 debuff。</summary>
    public abstract override PowerType Type { get; }

    /// <summary>
    /// 堆叠方式。Counter 最常见：重复施加只是增加层数（如中毒）；
    /// Single 表示不叠加（如壁垒）。
    /// </summary>
    public abstract override PowerStackType StackType { get; }
}