using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 急板（Prestissimo）：每回合开始时额外抽 Amount 张牌。
///
/// StackType 是 Counter：**层数就是"额外抽几张"**，所以打第二张急板会变成每回合 +4 张
/// （与迸发/变奏曲/独角戏的"层数即强度"口径一致）。
///
/// **额外抽牌走 <see cref="ModifyHandDraw"/>**（并进开局手牌抽牌数），与本体
/// `BagOfPreparation` / `DrawCardsNextTurnPower` 同一写法；抽到乐曲牌仍会照常自动打出
/// （`AfterCardDrawnEarly` 不区分 fromHandDraw），抽到魂缚牌也照吃限制。
/// ⚠️ 不要改回 `AfterPlayerTurnStart` 里 `CardPileCmd.Draw`：遗物「小提琴」（Fiddle）
/// 的 `ShouldDraw` 只放行 fromHandDraw=true，回合开始钩子里的额外抽会被整段吞掉。
/// </summary>
public sealed class PrestissimoPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：层数即每回合额外抽的张数。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 每层 +1 张开局手牌：作为手牌抽牌数的一部分，吃得到小提琴的 `fromHandDraw=true` 放行。
    /// （多人时该钩子对每个玩家都会调用一次，所以只处理自己。）
    /// </summary>
    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner.Player) return count;
        return count + Amount;
    }
}
