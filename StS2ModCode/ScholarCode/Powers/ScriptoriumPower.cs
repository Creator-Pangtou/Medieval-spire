using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>每回合第一张法术。仅在中途首次取得时查一次出牌历史。</summary>
public sealed class ScriptoriumPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override object InitInternalData() => new SpellWindow();
    private SpellWindow Window => GetInternalData<SpellWindow>();
    internal int Bonus(CardModel card) => Window.Bonus(card, Amount);

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Owner.Player is { } player && cardPlay.Card.Owner == player && Window.Begin(cardPlay, Amount))
        {
            Flash();
            WisdomVisuals.RefreshHandSpells(player);
        }
        return Task.CompletedTask;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (Owner.Player is { } player && CombatState is { } combat)
            Window.Reset(!CombatManager.Instance.History.CardPlaysStarted.Any(e =>
                e.HappenedThisTurn(combat) && e.CardPlay.Card.Owner == player && SpellRules.IsSpell(e.CardPlay.Card)));
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
        {
            Window.Reset(true);
            if (Owner.Player is { } player) WisdomVisuals.RefreshHandSpells(player);
        }
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner.Player == player) WisdomVisuals.RefreshHandSpells(player);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
        {
            Window.Reset(false);
            if (Owner.Player is { } player) WisdomVisuals.RefreshHandSpells(player);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Window.Finish(cardPlay) > 0 && Owner.Player is { } player)
            WisdomVisuals.RefreshHandSpells(player);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power == this && Owner.Player is { } player) WisdomVisuals.RefreshHandSpells(player);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (oldOwner.Player is { } player) WisdomVisuals.RefreshHandSpells(player);
        return Task.CompletedTask;
    }
}
