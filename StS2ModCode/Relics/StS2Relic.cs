using BaseLib.Abstracts;
using BaseLib.Extensions;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 模组的遗物基类：自动从 StS2Mod/images/relics/ 加载图标，缺失时回退占位图。
/// </summary>
public abstract class StS2Relic : CustomRelicModel
{
    public override string PackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".RelicImagePath();
    protected override string PackedIconOutlinePath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}_outline.png".RelicImagePath();
    protected override string BigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigRelicImagePath();
}