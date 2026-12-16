using BaseLib.Abstracts;
using BaseLib.Extensions;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 盗贼的遗物基类：自动从 <c>ThiefMod/images/relics/</c> 加载图标，缺图时回退占位图。
///
/// 与 <c>ThiefCard</c> / <c>ThiefPower</c> 同一形制（主树的 <c>StS2Relic</c> 是它的孪生兄弟，
/// 合并时把命名空间与资源根换掉即可）。图标路径由 <c>Id.Entry</c> 推导：
/// 类名 <c>LuckyCoin</c> → <c>lucky_coin.png</c>，所以**改名必须同步改图名**。
///
/// ⚠️ 遗物**不像卡牌那样把池标在基类上** —— 每件遗物各自打 <c>[Pool(typeof(ThiefRelicPool))]</c>，
/// 漏了会在运行期崩。
/// </summary>
public abstract class ThiefRelic : CustomRelicModel
{
    /// <summary>小图标（顶部栏/图鉴），128×128。</summary>
    public override string PackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".RelicImagePath();

    /// <summary>剪影（衬在图标背后的纯黑 alpha），128×128。</summary>
    protected override string PackedIconOutlinePath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}_outline.png".RelicImagePath();

    /// <summary>大图标（查看/奖励展示），256×256。</summary>
    protected override string BigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigRelicImagePath();
}
