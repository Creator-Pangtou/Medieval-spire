using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 模组的遗物基类：自动从 BardMod/images/relics/ 加载图标，缺失时回退占位图。
/// </summary>
public abstract class BardRelic : CustomRelicModel
{
    public override string PackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".RelicImagePath();
    protected override string PackedIconOutlinePath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}_outline.png".RelicImagePath();
    protected override string BigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigRelicImagePath();

    /// <summary>
    /// 任何旋律触发（升调/降调/落幕）时的回调——供「手鼓」这类**遗物**覆写。
    /// 由 <see cref="StS2Mod.BardCode.Utils.MelodyHelper.BroadcastMelodyTriggered"/> 调用，
    /// 与 <see cref="StS2Mod.BardCode.Cards.BardCard.OnMelodyTriggered"/>、
    /// <see cref="StS2Mod.BardCode.Powers.BardPower.OnMelodyTriggered"/> 是同一条广播的三侧
    /// （卡牌侧给休止符、power 侧给余音绕梁、遗物侧给手鼓），语义与时机完全一致。默认什么都不做。
    ///
    /// 注意它**每触发一次就会被调用一次**（合奏形态下同一张牌可能连发多次），
    /// 所以"每回合只算第一次"这类计数要在实现里自己设闸。
    /// </summary>
    public virtual Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword) => Task.CompletedTask;
}