using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 盗亦有道（Honor Among Thieves）：**每当你生成一张非黑色牌，把它升级**。
///
/// 与「黑夜使者」共用同一个触发点（<c>AfterCardGeneratedForCombat</c>，为什么是它、
/// `creator` 为什么要判 —— 见 <see cref="NightbringerPower"/> 的类注释），
/// 差别只是把"打伤害"换成"升级那张牌"。
///
/// ## 为什么是"同步升级"而不是等下一个钩子
/// `CardCmd.Upgrade` 是**同步**的（内部只改卡面数据并刷新节点），
/// 而本钩子派发时那张牌**已经进了手牌**（引擎的顺序是先 `Add` 再派发），
/// 所以当场升级既安全、又能让玩家立刻看到卡面变成升级版。
///
/// ⚠️ 只升 `IsUpgradable` 的牌：不可升级的（状态/诅咒/某些 token）直接跳过，
/// 否则会抛异常。
///
/// 本 power 自身的升级收益是**「固有」**（设计稿的 `（固有）`），与这条效果无关。
/// </summary>
public sealed class HonorAmongThievesPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数只表示"有没有在场"（不做倍率）—— 效果是布尔的，叠层没意义。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (creator != Owner.Player) return Task.CompletedTask;
        if (!FinessePower.IsMyNonBlackCard(card, Owner)) return Task.CompletedTask;
        if (!card.IsUpgradable) return Task.CompletedTask;

        CardCmd.Upgrade(card, CardPreviewStyle.None);
        return Task.CompletedTask;
    }
}
