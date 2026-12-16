using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 学富五车（Well Read）：**回合结束时，每有一张手牌获得 N 点格挡**（N = 层数）。
///
/// ⚠️ 时机必须是 <see cref="BeforeSideTurnEnd"/>（= `Hook.BeforeTurnEnd`），**不能用
/// <see cref="AfterSideTurnEnd"/>**：引擎的回合末分两段——
/// `EndPlayerTurnPhaseOne`（BeforeTurnEnd → 虚无消耗 → BeforeFlush）之后才是
/// `EndPlayerTurnPhaseTwo` 的 `FlushPlayerHand`（**弃牌**）→ `Hook.AfterTurnEnd`
/// （= AfterSideTurnEnd）。也就是说 `AfterSideTurnEnd` 触发时手牌**已经弃光了**，
/// 数出来恒为 0，格挡永远拿不到（2026-11-22 实机确认后改正）。
///
/// 用 `BeforeSideTurnEnd` 的另一个好处：此时虚无牌还没被消耗，数到的就是玩家看到的完整手牌。
///
/// 账本口径**照抄本体遗物「斗篷扣」CloakClasp**：同样是 `BeforeSideTurnEnd`、同样按
/// `手牌数 × 每张格挡`、同样用 **`ValueProp.Unpowered`** —— 即这口格挡**不吃**敏捷/覆甲，
/// 是纯面板值。改这两处任何一处都要同步另一边，否则同一类效果会出现两种数值。
/// </summary>
public sealed class WellReadPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;
        if (Owner.Player is not { } player || player.PlayerCombatState is null) return;

        int cards = PileType.Hand.GetPile(player).Cards.Count;
        if (cards <= 0) return;

        Flash();
        await CreatureCmd.GainBlock(
            Owner, cards * Amount, ValueProp.Unpowered, cardPlay: null);
    }
}
