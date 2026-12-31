using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using TrainerMod.Content.Powers;
using TrainerMod.Keywords;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

public sealed class CallAndResponseTrainer() : TriggerCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private int lastRound = -1;
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Instinct", 2)];
    protected override void OnUpgrade() => DynamicVars["Instinct"].UpgradeValueBy(1);

    public override Task AfterEnergySpent(CardModel card, int amount)
    {
        if (amount <= 0 || CombatState is not { } combat || combat.RoundNumber == lastRound
            || !LastEnergySpent.ByTeammate(card, Owner)) return Task.CompletedTask;

        // 同一张牌的所有队友共用这一次机会，在自动打出前先占用，避免嵌套触发。
        lastRound = combat.RoundNumber;
        return TriggerAsync(new BlockingPlayerChoiceContext());
    }

    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        var front = FormationTargets.Living(Owner).FirstOrDefault();
        if (front == null) return Task.CompletedTask;
        int points = DynamicVars["Instinct"].IntValue;
        return InstinctEngine.Grant(ctx, Owner, beast => beast == front ? points : 0);
    }
}

// 原版 AnyAlly 只检查阵营。交牌时，拖放和实际结算均只允许其他存活玩家。
public abstract class TeammateSkill(int cost, CardRarity rarity) : TrainerCard(cost, CardType.Skill, rarity, TargetType.AnyAlly)
{
    public sealed override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    internal bool CanSelect(Creature? target) =>
        target is { IsAlive: true, Player: { } ally } && ally != Owner && target.Side == Owner.Creature.Side;
}

public sealed class ExchangePreyTrainer() : TeammateSkill(0, CardRarity.Uncommon)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Cards", 1)];
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1);
    protected override bool IsPlayable => Owner?.PlayerCombatState?.Hand.Cards.Any(c => c != this) == true;

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (!CanSelect(play.Target) || play.Target?.Player is not { } recipient) return;
        var chosen = (await CardSelectCmd.FromHand(ctx, Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1), c => c != this, this)).FirstOrDefault();
        if (chosen == null || chosen.Owner != Owner || chosen.Pile?.Type != PileType.Hand || !CanSelect(play.Target)) return;

        await CardPileCmd.GiveToAnotherPlayer(chosen, recipient, PileType.Hand);
        if (chosen.Owner == recipient && Owner.Creature.IsAlive)
            await CardPileCmd.Draw(ctx, DynamicVars["Cards"].IntValue, Owner);
    }
}

public sealed class SharedHarvestTrainer() : TrainerCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger), HoverTipFactory.Static(StaticHoverTip.Block)];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 3)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<SharedHarvestTrainerPower>(ctx, Owner.Creature, DynamicVars["Amount"].BaseValue, Owner.Creature, this);
}

public sealed class ScarsTrainer() : TrainerCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 2)];
    protected override void OnUpgrade() => DynamicVars["Amount"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<ScarsTrainerPower>(ctx, Owner.Creature, DynamicVars["Amount"].BaseValue, Owner.Creature, this);
}
