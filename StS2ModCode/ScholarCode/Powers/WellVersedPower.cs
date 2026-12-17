using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 博览群书：每回合手牌首次达到 10 张时，获得 N 点能量（N = 层数）。
///
/// 两个触发点：
///   · AfterPlayerTurnStart：抽牌之后查一次——"上回合保留了 10 张"时靠它直接触发；
///   · AfterCardChangedPiles：有牌进入手牌时查一次（抽牌/生成牌中途到 10 也会触发）。
/// 每回合只一次：用 PlayerCombatState.TurnNumber 记账（多人同步的稳定值）。
/// </summary>
public sealed class WellVersedPower : ScholarPower
{
    private const int Threshold = 10;

    private int _lastTurn = -1;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        await TryTrigger(choiceContext, player);
    }

    public override async Task AfterCardChangedPiles(
        CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (Owner.Player is not { } player) return;
        if (card.Owner != player) return;
        if (card.Pile?.Type != PileType.Hand) return;

        await TryTrigger(new ThrowingPlayerChoiceContext(), player);
    }

    private async Task TryTrigger(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.PlayerCombatState is not { } state) return;
        // 只认玩家回合（敌方回合里手牌偶发变化不该算"每回合首次"）。
        if (player.Creature.CombatState is not { CurrentSide: CombatSide.Player }) return;
        if (state.TurnNumber == _lastTurn) return;

        int handCount = PileType.Hand.GetPile(player).Cards.Count;
        if (handCount < Threshold) return;

        _lastTurn = state.TurnNumber;

        Flash();
        await PlayerCmd.GainEnergy(Amount > 0 ? Amount : 1, player);
    }
}
