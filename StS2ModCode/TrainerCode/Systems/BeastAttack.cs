using MedievalSpire.CardEffects.Trainer;
using System;
using System.Linq;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Enchantments;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Piles;
using TrainerMod.Content.Powers;

namespace TrainerMod.Systems;

internal static class BeastAttack
{
    // FromCard 默认使用主人，FromOsty 仅允许奥斯提。保留卡牌来源，只替换攻击者。
    private static readonly Action<AttackCommand, Creature> SetAttacker =
        AccessTools.PropertySetter(typeof(AttackCommand), nameof(AttackCommand.Attacker))
            .CreateDelegate<Action<AttackCommand, Creature>>();

    internal static AttackCommand Build(TrainerCommandCard card, Creature beast, int hits)
    {
        var attack = DamageCmd.Attack(card.DynamicVars.Damage.BaseValue)
            .FromCard(card, null).WithNoAttackerAnim().WithHitCount(hits);
        SetAttacker(attack, beast);
        return attack;
    }

    internal static Creature[] LivingReceivers(IEnumerable<IEnumerable<DamageResult>> hits) =>
        hits.SelectMany(group => group).Select(r => r.Receiver).Where(c => c.IsAlive).Distinct().ToArray();

    internal static async Task Execute(PlayerChoiceContext ctx, TrainerCommandCard card,
        Creature beast, Creature? target, int hits)
    {
        if (beast.CombatState is not { } combat || !beast.IsAlive) return;
        var attack = Build(card, beast, hits);
        if (card is ClawCommand or RoarTrainer) attack.Attach();
        if (card is RendTrainer) attack.WithHitVfxNode(CrimsonCue.OnHit(card));
        if (target != null) attack.Targeting(target);
        else attack.TargetingAllOpponents(combat);
        var cover = card.Owner.Creature.GetPower<TakeCoverTrainerPower>();
        if (cover != null) cover.ActiveCommand = card;
        try { await attack.Execute(ctx); }
        finally { if (cover != null) cover.ActiveCommand = null; }
        if (cover != null && attack.Results.Any(group => group.Any()) &&
            card.Owner.Creature.GetPower<TakeCoverTrainerPower>() == cover)
            await PowerCmd.Decrement(cover);

        // 墨影和蜷身都按本次攻击实际命中的存活目标结算，多段只处理一次。
        var receivers = LivingReceivers(attack.Results);
        if (card.Enchantment is Inky { Status: EnchantmentStatus.Normal } ink && receivers.Length > 0)
            await PowerCmd.Apply<WeakPower>(ctx, receivers, ink.DynamicVars.Weak.BaseValue, beast, card);
        var curls = receivers
            .SelectMany(c => c.Powers.OfType<CurlUpPower>()).ToList();
        if (curls.Count == 0) return;
        var play = new CardPlay
        {
            Card = card, Player = card.Owner, Target = target, ResultPile = CommandPile.CommandPileType,
            Resources = default, IsAutoPlay = true, PlayIndex = 0, PlayCount = 1
        };
        foreach (var curl in curls)
        {
            ctx.PushModel(curl);
            try { await curl.AfterCardPlayed(ctx, play); }
            finally { ctx.PopModel(curl); }
        }
    }
}
