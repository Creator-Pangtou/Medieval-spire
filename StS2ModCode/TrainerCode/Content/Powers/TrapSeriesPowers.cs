using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Powers;
using TrainerMod.Keywords;
using TrainerMod.Systems;

namespace TrainerMod.Content.Powers;

public sealed class MusterTrainerPower : LegionPower
{
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterEnergyReset(Player player)
    {
        var owner = Owner;
        if (player != owner.Player) return;
        await PowerCmd.Remove(this);
        await PowerCmd.Apply<MusterActivePower>(new BlockingPlayerChoiceContext(), owner, 1, owner, null);
    }
}

public sealed class MusterActivePower : LegionPower
{
    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card.Owner != Owner.Player || card.Type != CardType.Attack;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
            await PowerCmd.Remove(this);
    }
}

public sealed class NatureTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    public override Task AfterPlayerTurnStart(PlayerChoiceContext ctx, Player player) =>
        player == Owner.Player ? InstinctEngine.Grant(ctx, player, _ => Amount) : Task.CompletedTask;
}

public sealed class SetTrapsTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];

    // 取样池属于驯兽师，创建出的战斗牌属于当前持有者。
    internal static IEnumerable<TriggerCard> Candidates(IEnumerable<CardModel> cards) =>
        MegaCrit.Sts2.Core.Factories.CardFactory.FilterForCombat(cards).OfType<TriggerCard>()
            .Where(card => card.Keywords.Contains(TrainerKeywords.Trigger));

    internal static CardModel CreateForHolder(ICombatState combat, TriggerCard model, Player player) =>
        combat.CreateCard(model, player);

    public override Task BeforeSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Player && Owner.Player is { } player && participants.Contains(Owner)
            ? AddTraps(player, Amount) : Task.CompletedTask;

    internal static async Task AddTraps(Player player, int count)
    {
        if (player.Creature.CombatState is not { } combat) return;
        var candidates = Candidates(ModelDb.CardPool<TrainerCardPool>().AllCards).Where(c => TrainerCompat.InRun(c, player));
        var pool = StS2Mod.MedievalCardPool.InStableOrder(candidates).ToList();
        if (pool.Count == 0) return;
        var added = new List<CardPileAddResult>();
        for (int i = 0; i < count && player.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding; i++)
        {
            var model = player.RunState.Rng.CombatCardGeneration.NextItem(pool);
            if (model == null) break;
            var card = CreateForHolder(combat, model, player);
            var result = await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Discard, player);
            if (result.success && card.Pile?.Type == PileType.Discard) added.Add(result);
        }
        if (added.Count == 0 || !LocalContext.IsMe(player) || CombatManager.Instance.IsOverOrEnding) return;
        var style = added.Count <= 5 ? CardPreviewStyle.HorizontalLayout : CardPreviewStyle.MessyLayout;
        CardCmd.PreviewCardPileAdd(added, 1.2f, style);
        await Cmd.Wait(1f);
    }
}

public sealed class TrapMasterTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger), HoverTipFactory.ForEnergy(this)];

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (originalCost <= 0 || card.Owner != Owner.Player || card is not TriggerCard ||
            !card.Keywords.Contains(TrainerKeywords.Trigger) || card.EnergyCost.CostsX) return false;
        modifiedCost = Math.Max(0, originalCost - Amount);
        return modifiedCost != originalCost;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext ctx, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this && Owner.Player?.PlayerCombatState is { } state)
            foreach (var card in state.Hand.Cards.OfType<TriggerCard>().ToArray())
                card.InvokeEnergyCostChanged();
        return Task.CompletedTask;
    }
}
