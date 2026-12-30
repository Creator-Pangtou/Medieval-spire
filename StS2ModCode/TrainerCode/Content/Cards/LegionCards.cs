using MedievalSpire.CardEffects.Trainer;
using MegaCrit.Sts2.Core.HoverTips;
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
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace TrainerMod.Content.Cards;

internal static class LegionEffects
{
    public static async Task Lose(PlayerChoiceContext ctx, Creature target, int amount, CardModel card)
    {
        if (amount > 0 && target.IsAlive)
            await CreatureCmd.Damage(ctx, target, amount, ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move,
                card.Owner.Creature, card, null);
    }

    public static TrainerCommandCard? RandomCommand(Player player, ModelId? exclude = null)
    {
        var candidates = ModelDb.CardPool<TrainerCardPool>().AllCards.OfType<TrainerCommandCard>()
            .Where(c => c.CanTargetOwnBeast && c.Id != exclude);
        var pool = StS2Mod.MedievalCardPool.InStableOrder(candidates).ToList();
        var model = player.RunState.Rng.CombatCardGeneration.NextItem(pool);
        return model == null ? null : player.Creature.CombatState?.CreateCard(model, player) as TrainerCommandCard;
    }
}

public sealed class WoundedBeast() : TrainerCommandCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("HpLoss", 3), new PowerVar<StrengthPower>(2)];
    protected override void OnUpgrade() => DynamicVars["HpLoss"].UpgradeValueBy(-1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => await Boost(ctx, Owner.Creature);
    public override Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution) => Boost(ctx, beast);
    private async Task<bool> Boost(PlayerChoiceContext ctx, Creature target)
    {
        await LegionEffects.Lose(ctx, target, DynamicVars["HpLoss"].IntValue, this);
        if (target.IsAlive) await PowerCmd.Apply<StrengthPower>(ctx, target, DynamicVars.Strength.BaseValue, target, this);
        return true;
    }
}

public sealed class SelfBind() : TrainerCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<TangledPower>()];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(11, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<NextTurnTangledPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
    }
}

public sealed class GatherStrengthTrainer() : TrainerCommandCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CommandBlockVar(2)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            var preview = ModelDb.Card<AmbushTrainer>().ToMutable();
            preview.AddKeyword(CardKeyword.Exhaust);
            yield return HoverTipFactory.FromCard(preview, IsUpgraded);
            foreach (var tip in preview.HoverTips) yield return tip;
        }
    }
    protected override void OnUpgrade() { }
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => Resolve(Owner.Creature, play);
    public override Task<bool> ExecuteAsBeast(PlayerChoiceContext ctx, Creature beast, CardPlay execution) => Resolve(beast, null);

    private async Task<bool> Resolve(Creature actor, CardPlay? play)
    {
        if (!actor.IsAlive || actor.CombatState is not { } battle) return false;
        if (play == null)
            await CreatureCmd.GainBlock(actor, CommandBlockVar.Enchanted(this, DynamicVars.Block.BaseValue), ValueProp.Move, null, fast: true);
        else
            await CreatureCmd.GainBlock(actor, DynamicVars.Block, play);
        var claw = battle.CreateCard<AmbushTrainer>(Owner);
        if (IsUpgraded) CardCmd.Upgrade(claw);
        claw.AddKeyword(CardKeyword.Exhaust);
        await CardPileCmd.AddGeneratedCardToCombat(claw, PileType.Hand, Owner);
        return true;
    }
}

public sealed class SharpClaw() : TrainerCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<AmbushTrainer>();

    protected override void OnUpgrade() => DynamicVars["Hits"].UpgradeValueBy(1);
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(2, ValueProp.Move), TrainerCompat.Hits(2)];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target == null || CombatState == null) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).WithHitCount(DynamicVars["Hits"].IntValue).Execute(ctx);
        if (CombatState == null) return;
        var card = CombatState.CreateCard<AmbushTrainer>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }
}

public sealed class Pursuit() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Turns", 2)];
    protected override void OnUpgrade() => DynamicVars["Turns"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];

    public override Task BeforeCombatStart()
    {
        WildernessSpirits.Warm(false);
        return base.BeforeCombatStart();
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } target || CombatState == null) return;
        await PowerCmd.Apply<PursuitPower>(ctx, target, DynamicVars["Turns"].IntValue, Owner.Creature, this);
        if (target.HasPower<PursuitPower>()) WildernessSpirits.Play(Owner.Creature, target);
    }
}

public sealed class SurveyField() : TriggerCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext ctx, Player player)
    {
        if (player != Owner) return Task.CompletedTask;
        return BeastCommands.GetBeasts(player).Any(c => BeastCommands.GetCommandPower(c) is { } slot && slot.Peek(0)?.LiveCard == null)
            ? TriggerAsync(ctx) : Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (LegionEffects.RandomCommand(Owner) is not { } card) return;
        if (IsUpgraded) CardCmd.Upgrade(card);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }
}

public sealed class SpurBeast() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];

    public override bool CanTargetOwnBeast => true;
    internal bool CanSpur(Creature? target) => target is { IsAlive: true } && (target.Monster is BeastModel || BeastCommands.GetCommandPower(target) is PrimalFormPower)
        && target.Side == Owner.Creature.Side && target.CombatState == Owner.Creature.CombatState;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Cards", 3)];
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Target is not { } beast || !CanSpur(beast)) return;
        await LegionEffects.Lose(ctx, beast, 3, this);
        if (Owner.Creature.IsAlive) await CardPileCmd.Draw(ctx, DynamicVars["Cards"].IntValue, Owner);
    }
}

public sealed class Countermeasure() : TrainerCard(1, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (CombatState is not { } state) return;
        // 快照真实意图，按出牌玩家的易伤等修正，避免读取本机显示值。
        var hits = state.HittableEnemies.Select(e => (enemy:e, amount:e.Monster!.NextMove.Intents
            .OfType<AttackIntent>().Sum(i => Math.Max(0, (int)Hook.ModifyDamage(Owner.RunState, state,
                Owner.Creature, e, i.DamageCalc!(), ValueProp.Move, null, null, ModifyDamageHookType.All,
                CardPreviewMode.None, out _)) * i.Repeats))).ToList();
        foreach (var hit in hits) await LegionEffects.Lose(ctx, hit.enemy, hit.amount, this);
    }
}

public sealed class ForelimbTraining() : TrainerCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("ExtraHits", 1)];
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<AmbushTrainer>();

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<ForelimbPower>(ctx, Owner.Creature, DynamicVars["ExtraHits"].IntValue, Owner.Creature, this);
}

public sealed class SwiftOrders() : TrainerCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Instinct", 3)];
    protected override void OnUpgrade() => DynamicVars["Instinct"].UpgradeValueBy(1);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command, TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<SwiftOrdersPower>(ctx, Owner.Creature, DynamicVars["Instinct"].IntValue, Owner.Creature, this);
}

public sealed class BloodthirstTrainer() : TrainerCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<BloodthirstTrainerPower>(ctx, Owner.Creature, 1, Owner.Creature, this);
}

public sealed class WatchFire() : TrainerCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 1)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        await PowerCmd.Apply<WatchFirePower>(ctx, Owner.Creature, DynamicVars["Amount"].BaseValue, Owner.Creature, this);
}

public sealed class PrimalWildness() : TriggerCard(2, CardType.Power, CardRarity.Ancient, TargetType.Self)
{
    public override Task BeforeCombatStart()
    {
        PrideCue.Warm(this);
        return base.BeforeCombatStart();
    }

    protected override bool StartsWithTrigger => false;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Beasts, TrainerHoverTips.Ancient("ALLOSAURUS"),
         TrainerHoverTips.Ancient("PTERANODON"), TrainerHoverTips.Ancient("DIPLODOCUS")];
    protected override void OnUpgrade() => AddKeyword(TrainerMod.Keywords.TrainerKeywords.Trigger);

    public override Task BeforeCombatStartLate() => IsUpgraded && AncientForm.Front(Owner) != null
        ? TriggerAsync(new BlockingPlayerChoiceContext()) : Task.CompletedTask;

    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        AncientForm.Transform(ctx, Owner);
}
