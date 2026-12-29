using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Piles;
using TrainerMod.Keywords;
using TrainerMod.Systems;
using TrainerMod.UI;

namespace TrainerMod.Content.Cards;

/// <summary>
/// 触发牌在各自的战斗钩子里判断条件，满足时 await TriggerAsync(context)。
/// 卡面写「[gold]触发[/gold]：条件。」；通用规则由关键词提示解释。
/// </summary>
public abstract class TriggerCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : TrainerCard(cost, type, rarity, target)
{
    public sealed override IEnumerable<CardKeyword> CanonicalKeywords =>
        StartsWithTrigger ? [TrainerKeywords.Trigger, .. OtherKeywords] : OtherKeywords;

    protected virtual bool StartsWithTrigger => true;

    protected virtual IEnumerable<CardKeyword> OtherKeywords => [];

    internal static bool CanPreviewFromPile(CardModel card) =>
        card.CombatState != null && card.Pile?.Type is PileType.Draw or PileType.Discard;

    // 只锁定当前实例。不同副本独立响应，避免同一张牌在移堆、出牌钩子中重入。
    private static readonly HashSet<CardModel> Resolving = new(ReferenceEqualityComparer.Instance);

    internal async Task TriggerAsync(PlayerChoiceContext context, Creature? target = null)
    {
        if (Pile is not { } pile || pile.Type is PileType.Exhaust or PileType.Play or PileType.Deck) return;
        if (!Keywords.Contains(TrainerKeywords.Trigger) || !CombatManager.Instance.IsInProgress
            || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead || !Resolving.Add(this)) return;

        try
        {
            var moved = await CardPileCmd.Add(this, PileType.Play);
            if (pile.Type == CommandPile.CommandPileType && Pile != pile)
                ReleaseCommandSlot();

            if (!moved.success || Pile?.Type != PileType.Play) return;
            bool played = false;
            void MarkPlayed() => played = true;
            Played += MarkPlayed;
            try { await CardCmd.AutoPlay(context, this, target); }
            finally { Played -= MarkPlayed; }
            // 被禁止打出的牌也会移堆，只有完成出牌才计入连环陷阱。
            if (played) await InstinctEngine.Triggered(context,Owner);
            if (played && this is not ChainTrap && Owner.PlayerCombatState is { } state)
                foreach (var chain in state.AllCards.OfType<ChainTrap>().ToList())
                    await chain.CountTrigger(context);
        }
        finally
        {
            Resolving.Remove(this);
        }
    }

    private void ReleaseCommandSlot()
    {
        foreach (var beast in BeastCommands.GetBeasts(Owner))
        {
            if (BeastCommands.GetCommandPower(beast) is not { } power) continue;
            for (int i = 0; i < power.PeekCount(); i++)
            {
                if (!ReferenceEquals(power.Peek(i)?.LiveCard, this)) continue;
                power.Take(i);
                CommandSlotBar.Refresh(beast);
                return;
            }
        }
    }
}

/// <summary>还击式条件。每段伤害独立判定，不改变圣骑士的还击。</summary>
public abstract class FullBlockTriggerCard(int cost, CardType type, CardRarity rarity, TargetType targetType)
    : TriggerCard(cost, type, rarity, targetType)
{
    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner.Creature || !props.IsPoweredAttack() || dealer == null
            || dealer.Side == target.Side || result.UnblockedDamage > 0)
            return Task.CompletedTask;

        return TriggerAsync(choiceContext);
    }
}
