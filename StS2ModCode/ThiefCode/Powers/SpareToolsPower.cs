using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.ThiefCode.Cards;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 备用工具的载体：**接下来 <c>Amount</c> 个回合，每回合开始时把一件随机工具放入手牌**。
/// 层数 = 还剩几个回合（可见，玩家要盯着它倒数）。
///
/// ## 为什么挂 `AfterPlayerTurnStart` 而不是 `AfterSideTurnStart`
/// 两个都在"回合开始"触发，但**「下 N 个回合」是"我的回合"**，用带 `Player` 参数的
/// `AfterPlayerTurnStart(choiceContext, player)` 语义最直白（吟游的「灵感」用的也是它）。
/// 而且它**在开局抽牌之后**（抽牌发生在 `AfterPlayerTurnStart` 之前），
/// 所以塞进来的工具牌不会挤掉开局手牌的位置。
///
/// ## 不会当场重复触发
/// 本 power 是在「备用工具」自己的 `OnPlay` 里挂上的，那时的 `AfterPlayerTurnStart` 早已跑过，
/// 所以"打出当回合立刻又给一张"不会发生 —— 第一张是 `OnPlay` 里直接给的，之后每回合一张。
///
/// ## 消耗用 `Decrement`
/// 层数就是剩余回合数，每回合末减 1，减到 0 时引擎自动移除（与本体 `FreeAttackPower` 的
/// `PowerCmd.Decrement` 同一套语义）。
/// </summary>
public sealed class SpareToolsPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 还剩几个回合会发牌。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        //⚠️ power 的 `Owner` 本身就是 Creature（卡那边才是 `Owner.Creature`），别多写一层。
        if (Owner.CombatState is not { } combatState) return;
        if (Amount <= 0) return;

        await ThiefTool.CreateRandomToolInHand(player, combatState);

        Flash();
        await PowerCmd.Decrement(this);
    }
}
