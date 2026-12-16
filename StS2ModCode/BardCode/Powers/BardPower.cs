using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 模组的 power（能力/状态）基类：自动从 BardMod/images/powers/ 加载图标。
/// debuff（如中毒、脆弱）和 buff（如力量、活力）都继承它。
/// </summary>
public abstract class BardPower : CustomPowerModel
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

    /// <summary>
    /// 任何旋律触发（升调/降调/落幕）时的回调——供「余音绕梁」这类**能力牌**覆写。
    /// 由 <see cref="StS2Mod.BardCode.Utils.MelodyHelper.BroadcastMelodyTriggered"/> 调用，
    /// 与 <see cref="StS2Mod.BardCode.Cards.BardCard.OnMelodyTriggered"/> 是同一套广播的两侧
    /// （卡牌侧给休止符，power 侧给余音绕梁）。默认什么都不做。
    /// </summary>
    public virtual Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword) => Task.CompletedTask;
}