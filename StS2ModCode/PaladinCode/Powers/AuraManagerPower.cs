using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 光环系统的隐藏管理器：每回合开始遍历光环牌堆。
///
/// 除了原生 <see cref="PaladinAuraCard"/>，也管理「神授之术」赋予的通用光环
/// （<see cref="GenericAura"/>）。通用光环的落点、替换、冲击、剩余回合都在这里处理。
/// </summary>
public sealed class AuraManagerPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => false;

    // 落点钩子对**手动与自动打出**一视同仁（2026-12-12 作者报：神授之术的通用光环被自动打出时
    // 不进光环堆）。引擎在 OnPlayWrapper 里把手动/自动打出都走同一条
    // `resultLocation = GetResultLocationForCardPlay(); Hook.ModifyCardPlayResultLocation(...)` 链，
    // 自动打出只是先移到 Play 堆、打完后同样按 resultLocation 落牌 —— 返回光环堆即可。
#if BETA
    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation cardLocation)
    {
        if (card.Owner != Owner.Player) return cardLocation;
        if (GenericAura.StateFor(card) is not { } state) return cardLocation;
        if (card.Owner is not { } owner) return cardLocation;

        // 持续 2 回合（打出那一次由 AfterCardPlayed 立即结算）。
        state.RemainingTurns = 2 + AuraAmplificationPower.BonusTurns(Owner);
        return new CardLocation(owner, AuraPile.Aura, CardPilePosition.Bottom);
    }
#else
    public override (PileType, CardPilePosition) ModifyCardPlayResultPileTypeAndPosition(
        CardModel card, bool isAutoPlay, ResourceInfo resources, PileType pileType, CardPilePosition position)
    {
        if (card.Owner != Owner.Player) return (pileType, position);
        if (GenericAura.StateFor(card) is not { } state) return (pileType, position);

        // 持续 2 回合（打出那一次由 AfterCardPlayed 立即结算）。
        state.RemainingTurns = 2 + AuraAmplificationPower.BonusTurns(Owner);
        return (AuraPile.Aura, CardPilePosition.Bottom);
    }
#endif

    public override async Task AfterCardPlayed(
        PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 自动打出与手动打出同口径（2026-12-12 作者口径：被自动打出的通用光环也要进堆并生效）：
        // 登记持续回合、替换同名牌旧光环、结算「冲击」。只跳过重放段（PlayIndex>0）。
        // 光环堆触发本身不走 OnPlayWrapper（走反射 OnPlay），不会到这里，不构成循环。
        if (cardPlay.PlayIndex != 0) return;
        if (cardPlay.Card is PaladinAuraCard) return;

        CardModel card = cardPlay.Card;
        if (card.Owner != Owner.Player) return;
        if (GenericAura.StateFor(card) == null) return;
        if (Owner.Player is not { } player) return;

        GenericAura.SetRemaining(card, 2 + AuraAmplificationPower.BonusTurns(Owner));

        // 原牌效果已经由卡牌自己的 OnPlay 按**正常出牌流程**结算过了（2026-11-12 作者口径）：
        // 不再压 OnPlay、也不用在这里补重放——引擎的 PlayCount 循环会对每个 PlayIndex
        // 各跑一次正常 OnPlay。这里只负责登记持续回合、替换同名牌旧光环与「冲击」额外触发。
        if (GenericAura.StateFor(card) is { } auraState)
        {
            auraState.TriggersPerTurnStart = 1;
        }

        CardPile pile = AuraPile.Aura.GetPile(player);
        List<CardModel> oldAuras = pile.Cards
            .Where(c => c != card && c.Id.Equals(card.Id))
            .ToList();

        foreach (CardModel old in oldAuras)
        {
            await PaladinAuraCard.MoveOutOfPile(choiceContext, old);
        }

        // 「冲击」的额外次数仍算光环触发（不是出牌）——走反射触发、屏蔽荆棘。
        if (Owner.GetPower<ImpactPower>() is not { } impact) return;

        for (int i = 0; i < impact.Amount; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding) break;
            await GenericAura.Trigger(choiceContext, card);
        }
    }

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || player.PlayerCombatState == null) return;
        if (!CombatManager.Instance.IsInProgress) return;

        // 玩家已死（放弃冒险/阵亡后引擎仍会走一次回合开始的清理流程）时不要触发光环：
        // 此刻出牌上下文已在收尾，AutoPlay 会把 POWER 从 choice context 栈上弹错，
        // 日志里表现为 "Tried to pop model POWER.STS2MOD-AURA_MANAGER_POWER" 异常。
        if (player.Creature.IsDead) return;

        CardPile pile = AuraPile.Aura.GetPile(player);
        List<CardModel> auras = pile.Cards
            .Where(card => card.Keywords.Contains(PaladinKeywords.Aura))
            .ToList();

        // 光环堆是队列：pile.Cards 顺序 = 先进入在左，触发也从左到右。
        foreach (CardModel card in auras)
        {
            if (CombatManager.Instance.IsOverOrEnding) break;
            if (card.Pile?.Type != AuraPile.Aura) continue;

            // 触发前在屏幕中央闪一下这张光环牌，让玩家看清是哪一个在生效。
            await AuraAnnouncement.ShowAsync(card);

            if (card is PaladinAuraCard aura)
            {
                // 回合开始永远只触发 1 次（重放只在打出时结算）。
                int times = Math.Max(1, aura.TriggersPerTurnStart);
                for (int i = 0; i < times; i++)
                {
                    if (CombatManager.Instance.IsOverOrEnding) break;
                    await aura.TriggerAuraAndNotify(choiceContext);
                }

                aura.RemainingTurns--;

                if (aura.RemainingTurns <= 0)
                {
                    await PaladinAuraCard.MoveOutOfPile(choiceContext, aura);
                }

                continue;
            }

            if (GenericAura.StateFor(card) is not { } state) continue;

            int genericTimes = Math.Max(1, state.TriggersPerTurnStart);
            for (int i = 0; i < genericTimes; i++)
            {
                if (CombatManager.Instance.IsOverOrEnding) break;
                if (card.Pile?.Type != AuraPile.Aura) break;
                await GenericAura.Trigger(choiceContext, card);
            }

            if (card.Pile?.Type != AuraPile.Aura) continue;

            state.RemainingTurns--;

            if (state.RemainingTurns <= 0)
            {
                await PaladinAuraCard.MoveOutOfPile(choiceContext, card);
            }
        }

        // 剩余回合数变了但牌堆内容没变；主动通知详情页重建卡面描述。
        pile.InvokeContentsChanged();
    }
}
