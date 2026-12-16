using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 「神授之术」给任意技能/攻击牌挂光环后的战斗内状态。
/// 普通字段不存档；光环牌本身是战斗克隆，存读档丢失剩余回合与现有 native aura 一致。
/// </summary>
internal sealed class GenericAuraState
{
    public TargetType OriginalTargetType;

    public int RemainingTurns;

    public int TriggersPerTurnStart = 1;
}

/// <summary>
/// 通用光环化：把一张普通技能/攻击牌变成“打出后进光环牌堆、回合开始触发”的牌。
///
/// **手动打出不经过本类**（2026-11-12 作者口径）：原牌照常走引擎的
/// <see cref="CardModel.OnPlay"/>，即正常出牌流程（活力/附魔/荆棘反伤都会生效），
/// 打完后由 `AuraManagerPower` 的落点钩子（0.111 是 `ModifyCardPlayResultLocation`，
/// 0.107 是 `ModifyCardPlayResultPileTypeAndPosition`）把落点改到光环堆。
/// 本类只负责**光环堆触发**（回合开始 / 冲击 / 神圣新星 / 审判光环）。
///
/// 触发的执行方式刻意不用 <see cref="CardCmd.AutoPlay"/>（那会写战斗历史/发出牌钩子/把牌搬走），
/// 而是照 TrainerMod 的 <c>BeastExecution</c> 反射调用 <see cref="CardModel.OnPlay"/>：
/// 不产生 CardPlay 历史、不算出牌、牌留在光环堆里；需要玩家选择的牌仍可正常弹选牌界面。
/// 触发期间 `AuraDamageDepth/AuraBlockDepth` 非零 → 荆棘被屏蔽。
/// </summary>
internal static class GenericAura
{
    private static readonly SpireField<CardModel, GenericAuraState> States = new(_ => null);

    private static readonly MethodInfo? OnPlayMethod =
        AccessTools.Method(typeof(CardModel), "OnPlay",
            [typeof(PlayerChoiceContext), typeof(CardPlay)]);

    public static void Mark(CardModel card)
    {
        // 已经带过通用光环的牌再次被选到时，保留最初的 TargetType。
        // ⚠️ 手动打出时**不改** card.TargetType：原本要选目标的牌仍走正常目标选择，
        // 只有光环堆触发（本类 Trigger）才按 OriginalTargetType 随机选（2026-11-20 口径）。
        TargetType original = States[card]?.OriginalTargetType ?? card.TargetType;
        States[card] = new GenericAuraState { OriginalTargetType = original };
    }

    public static GenericAuraState? StateFor(CardModel card) => States[card];

    /// <summary>
    /// 复制品继承光环状态。引擎的 <c>CreateClone</c> 只复制牌面本地关键词，
    /// <see cref="States"/> 是按实例挂的 SpireField，不会自动带过去 ——
    /// 音乐盒（以及任何走 <c>CreateClone</c>/<c>CreateDupe</c> 的效果）产生的复制品
    /// 因此看起来「没有光环」、打出时也不会进光环堆。这里把原始目标类型复制给复制品，
    /// 并确保「光环」关键词也在；持续回合由 <see cref="AuraManagerPower"/> 在首次打出时重新计。
    /// </summary>
    public static void CopyStateToClone(CardModel source, CardModel clone)
    {
        if (ReferenceEquals(source, clone)) return;
        if (clone.IsCanonical || !clone.IsMutable) return;
        if (States[source] is not { } sourceState) return;

        States[clone] = new GenericAuraState { OriginalTargetType = sourceState.OriginalTargetType };

        if (!clone.Keywords.Contains(PaladinKeywords.Aura))
        {
            clone.AddKeyword(PaladinKeywords.Aura);
        }
    }


    public static void SetRemaining(CardModel card, int turns)
    {
        if (States[card] is { } state) state.RemainingTurns = turns;
    }

    public static async Task EnsureManager(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature.GetPower<AuraManagerPower>() != null) return;

        await PowerCmd.Apply<AuraManagerPower>(
            choiceContext, player.Creature, 1m, player.Creature, null, silent: true);
    }

    /// <summary>
    /// 执行通用光环的原牌效果（不产生出牌记录，牌不动）。
    ///
    /// **「触发」口径与原生光环一致（作者 2026-11-11）**：只有真正的光环触发才走这里
    /// （回合开始、冲击的额外次数、神圣新星 / 审判光环的主动触发），所以
    /// <paramref name="notifyAsTrigger"/> 目前所有调用方都是默认 true；
    /// 手动打出已改为正常出牌流程，不再经过本方法。
    /// </summary>
    public static async Task Trigger(
        PlayerChoiceContext choiceContext, CardModel card, bool notifyAsTrigger = true)
    {
        if (OnPlayMethod == null) return;
        if (States[card] is not { } state) return;
        if (card.Owner is not { } owner) return;
        if (card.CombatState == null) return;

        Creature? target = PickTarget(owner, state.OriginalTargetType);
        if (IsSingleTarget(state.OriginalTargetType) && target == null) return;

        // 重入保护：这张牌已经在本次光环触发链里（例如神圣新星把自己也变成了光环，
        // 触发时随机挑到自己）→ 直接跳过。递归是异步的，环一旦成立就永远不返回，
        // 表现是战斗卡死、日志停在触发那一刻、没有任何异常。
        if (!AuraTriggerGuard.TryEnter(card))
        {
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] generic aura trigger skipped (already in chain): {card.Id.Entry}");
            return;
        }

        // 与原生光环同一表现：只有"真触发"才响金色圆环（打出不算触发）。
        if (notifyAsTrigger)
        {
            AuraRingVfx.Show(owner);
        }

#if BETA
        var play = new CardPlay
        {
            Card = card,
            Player = owner,
            Target = target,
            ResultPile = AuraPile.Aura,
            Resources = new ResourceInfo
            {
                EnergySpent = 0,
                EnergyValue = 0,
                StarsSpent = 0,
                StarValue = 0
            },
            IsAutoPlay = true,
            PlayIndex = 0,
            PlayCount = 1
        };
#else
        var play = new CardPlay
        {
            Card = card,
            Target = target,
            ResultPile = AuraPile.Aura,
            Resources = new ResourceInfo
            {
                EnergySpent = 0,
                EnergyValue = 0,
                StarsSpent = 0,
                StarValue = 0
            },
            IsAutoPlay = true,
            PlayIndex = 0,
            PlayCount = 1
        };
#endif

        PaladinAuraCard.AuraDamageDepth++;
        PaladinAuraCard.AuraBlockDepth++;
        try
        {
            if (OnPlayMethod.Invoke(card, [choiceContext, play]) is Task task)
            {
                await task;
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] generic aura trigger failed for {card.Id.Entry}: {e.Message}");
        }
        finally
        {
            PaladinAuraCard.AuraDamageDepth--;
            PaladinAuraCard.AuraBlockDepth--;
            AuraTriggerGuard.Exit(card);
        }

        // 「光环余波」等"触发光环时会…"的效果（打出不算触发，只有真触发才通知）。
        if (notifyAsTrigger)
        {
            await AuraAftermathPower.NotifyAsync(choiceContext, card.Owner);
            // 「圣钉」一类"每触发 N 次光环"的监听：与光环余波同一口径。
            await AuraTriggerSignal.RaiseAsync(choiceContext, card.Owner);
        }
    }

    public static Creature? PickTarget(Player owner, TargetType originalTargetType)
    {
        if (owner.Creature.CombatState is not { } combatState) return null;

        return originalTargetType switch
        {
            TargetType.AnyEnemy => owner.RunState.Rng.CombatTargets.NextItem(combatState.HittableEnemies),
            TargetType.AnyAlly => owner.RunState.Rng.CombatTargets.NextItem(
                combatState.Allies.Where(c => c.IsAlive && c.IsPlayer && c != owner.Creature).ToList()),
            TargetType.AnyPlayer => owner.RunState.Rng.CombatTargets.NextItem(
                combatState.PlayerCreatures.Where(c => c.IsAlive).ToList()),
            _ => null
        };
    }

    /// <summary>
    /// 手动/自动打出时用的目标：**引擎给了目标就原样保留**（手动打出由玩家选）；
    /// 只有没给目标（自动打出）且原牌是单目标类型时，才随机补一个。
    /// </summary>
    public static Creature? PickTargetForPlay(Player owner, TargetType originalTargetType, Creature? chosen)
        => chosen ?? (IsSingleTarget(originalTargetType) ? PickTarget(owner, originalTargetType) : null);

    public static bool IsSingleTarget(TargetType targetType)
        => targetType is TargetType.AnyEnemy or TargetType.AnyAlly or TargetType.AnyPlayer;
}
