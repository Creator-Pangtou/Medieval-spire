using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>下一张法术消耗开打时的聚能层数。未使用则跨回合保留。</summary>
public sealed class ConcentrationPower : ScholarPower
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
        Window.Reset(true);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int spent = Window.Finish(cardPlay);
        if (spent <= 0) return;
        if (Amount <= spent)
            await PowerCmd.Remove(this);
        else
        {
            Window.Reset(true);
            await PowerCmd.ModifyAmount(choiceContext, this, -spent, Owner, null);
        }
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
