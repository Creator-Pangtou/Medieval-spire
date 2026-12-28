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
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using TrainerMod.Keywords;

namespace TrainerMod.Content.Powers;

public sealed class ForestDealTrainerPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override string CustomPackedIconPath => TrainerPowerIcons.PathFor(this, false);
    public override string CustomBigIconPath => TrainerPowerIcons.PathFor(this, true);
    public override string CustomBigBetaIconPath => CustomBigIconPath;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner.Player is { } player && Amount > 0)
            room.AddExtraReward(player, new GoldReward(Amount, player));
        return Task.CompletedTask;
    }
}

public sealed class EffortlessTrainerPower : LegionPower
{
    internal static bool Counts(CardPlay play, Player player) =>
        play.Player == player && !play.IsAutoPlay && play.Card.Type == CardType.Attack;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || Owner.Player is not { } player || !participants.Contains(Owner)) return;
        // Include manual attacks played before this power was acquired.
        if (CombatManager.Instance.History.CardPlaysFinished.Any(e =>
            e.HappenedThisTurn(Owner.CombatState) && Counts(e.CardPlay, player))) return;
        Flash();
        await PowerCmd.Apply<DrawCardsNextTurnPower>(ctx, Owner, Amount, Owner, null);
    }
}

public sealed class PassiveIncomeTrainerPower : LegionPower
{
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    private int remaining = 4;
    public override int DisplayAmount => remaining;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger), HoverTipFactory.ForEnergy(this)];

    internal bool Advance()
    {
        if (--remaining > 0) return false;
        remaining = 4;
        return true;
    }

    internal async Task CountTriggerAsync()
    {
        bool payout = Advance();
        InvokeDisplayAmountChanged();
        if (!payout) return;
        Flash();
        await PlayerCmd.GainEnergy(Amount, Owner.Player!);
    }
}

public sealed class FlashTrapTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];

    internal bool Matches(CardModel card) =>
        card is TrainerMod.Content.Cards.TriggerCard && card.Owner == Owner.Player && card.Keywords.Contains(TrainerKeywords.Trigger);

    public override async Task AfterCardDrawn(PlayerChoiceContext ctx, CardModel card, bool fromHandDraw)
    {
        if (!Matches(card) || Owner.CombatState is not { } combat) return;
        Flash();
        await StS2Mod.StS2ModCode.Compat.EngineCompat.DamageAsync(ctx, combat.HittableEnemies, Amount, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, Owner, null, null);
    }
}
