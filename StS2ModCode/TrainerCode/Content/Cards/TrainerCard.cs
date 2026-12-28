using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Keywords;

namespace TrainerMod.Content.Cards;

[Pool(typeof(TrainerCardPool))]
public abstract class TrainerCard(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true)
    : CustomCardModel(cost, type, rarity, target, showInCardLibrary)
{
    protected virtual string FallbackPortraitPath => MegaCrit.Sts2.Core.Helpers.ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/defend_necrobinder.tres");

    public sealed override string PortraitPath
    {
        get
        {
            var entry = Id.Entry;
            var name = entry[(entry.LastIndexOf('-') + 1)..].ToLowerInvariant();
            const string root = Trainer.ResourceRoot;
            var path = $"{root}/images/card_portraits/trainer/{name}.png";
            return Godot.ResourceLoader.Exists(path) ? path : FallbackPortraitPath;
        }
    }

    public sealed override string CustomPortraitPath => PortraitPath;
    public sealed override string BetaPortraitPath => PortraitPath;

    // 鞭策也可以指定野兽，但不会进入指令栏。
    public virtual bool CanTargetOwnBeast => false;

    public static bool CanTargetBeasts([NotNullWhen(true)] CardModel? card)
        => card is TrainerCard { CanTargetOwnBeast: true };
}

/// <summary>只有明确实现野兽执行逻辑的原生指令牌可以交付。</summary>
public abstract class TrainerCommandCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : TrainerCard(cost, type, rarity, target)
{
    public override bool CanTargetOwnBeast => true;
    public static bool UsesSlotDrop(CardModel card) => card is TrainerCommandCard { CanTargetOwnBeast: true }
        && card.TargetType is TargetType.Self or TargetType.AllAllies or TargetType.AllEnemies;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [TrainerKeywords.Command];

    // An owned beast can receive the command through its slot, never the attack itself.
    internal bool CanStrike(Creature? target) =>
        target is { IsAlive: true } && target.Side != Owner.Creature.Side;

    private int? freeDeliveryTurn;

    internal void MakeFreeOnceThisTurn()
    {
        freeDeliveryTurn = Owner.PlayerCombatState?.TurnNumber;
        EnergyCost.SetThisTurnOrUntilPlayed(0);
    }

    internal void ConsumeFreeDelivery()
    {
        if (freeDeliveryTurn is not int turn || Owner.PlayerCombatState?.TurnNumber != turn) return;
        freeDeliveryTurn = null;
        if (EnergyCost.AfterCardPlayedCleanup()) InvokeEnergyCostChanged();
    }

    public override Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Card == this) freeDeliveryTurn = null;
        return Task.CompletedTask;
    }

    internal Creature? PreviewActor { get; set; }

    protected Task AttackAsBeast(PlayerChoiceContext ctx, Creature beast, Creature? target, int hits = 1) =>
        TrainerMod.Systems.BeastAttack.Execute(ctx, this, beast, target, hits);

    public abstract Task<bool> ExecuteAsBeast(PlayerChoiceContext choiceContext, Creature beast, CardPlay execution);
}
