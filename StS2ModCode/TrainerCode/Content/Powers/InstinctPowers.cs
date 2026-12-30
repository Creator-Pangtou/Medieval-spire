using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using MegaCrit.Sts2.Core.HoverTips;

namespace TrainerMod.Content.Powers;

public sealed class PrimalFormPower : BeastCommandPower
{
    private MedievalSpire.CardEffects.Trainer.PrimalShift? _shift;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _shift ??= MedievalSpire.CardEffects.Trainer.PrimalShift.Start(this);
        return base.AfterApplied(applier, cardSource);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _shift?.Removed();
        _shift = null;
        return base.AfterRemoved(oldOwner);
    }

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task BeforeSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || Owner.Player is not { } player || !Owner.IsAlive ||
            !participants.Contains(Owner)) return Task.CompletedTask;
        return InstinctEngine.Grant(ctx, player, creature => creature == Owner ? Amount : 0);
    }
}
public sealed class HandsOnTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Command, HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger)];

    internal static bool Qualifies(CardModel card, bool auto, bool first) =>
        !auto && first && (card is TrainerMod.Content.Cards.TrainerCommandCard { CanTargetOwnBeast: true } ||
            card is TrainerMod.Content.Cards.TriggerCard && card.Keywords.Contains(TrainerMod.Keywords.TrainerKeywords.Trigger));

    public override async Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Player == Owner.Player && Qualifies(play.Card, play.IsAutoPlay, play.IsFirstInSeries))
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class StoneTossPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command];
}
public sealed class ReflexTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts,TrainerHoverTips.Instinct,HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger)];
}
