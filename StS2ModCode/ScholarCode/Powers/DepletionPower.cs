using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 枯竭（Depletion）：**无法打出法术牌**，每回合衰减 1 层。
///
/// 由「法术」的透支产生（每透支 1 点能量 +1 层，见
/// <see cref="Cards.ScholarCard.ApplyOverdraftAsync"/>）；拦截在
/// <see cref="Cards.ScholarCard.IsPlayable"/>。
///
/// 衰减时机 = **自己回合开始**（`AfterSideTurnStart`，participants 含自己）：
/// 透支 1 层 → 当回合剩余时间不能再放法术，下回合开始清零；
/// 透支 2 层 → 下回合整回合仍然锁着，再下回合恢复。
/// </summary>
public sealed class DepletionPower : ScholarPower
{
    /// <summary>
    /// 单场战斗的「获得枯竭」账本（按事件计，不按层数；「法力涌动」读取）。
    /// ⚠️ 玩家的 <see cref="Creature"/> **跨战斗复用**（只在 run 里创建一次），
    /// 所以不能把次数裸挂在 Creature 上——必须记战斗实例，换战斗自动清零。
    /// </summary>
    private sealed class GainCounter
    {
        public ICombatState? Combat;
        public int Count;
    }

    private static readonly SpireField<Creature, GainCounter> GainsThisCombat =
        new(_ => new GainCounter());

    /// <summary>该生物**本场战斗**中获得过多少次枯竭（不在战斗中 / 换战斗后为 0）。</summary>
    public static int GainCountOf(Creature creature)
    {
        // 索引器的静态类型是 TVal?，但默认工厂保证不会真的返回 null。
        GainCounter counter = GainsThisCombat[creature]!;
        ICombatState? combat = creature.CombatState;
        return combat is not null && counter.Combat == combat ? counter.Count : 0;
    }

    /// <summary>记一次「获得枯竭」（首次施加或叠层，包括被魔力花压到 0 的意图）。</summary>
    private static void RecordGain(Creature creature)
    {
        ICombatState? combat = creature.CombatState;
        if (combat is null) return;

        GainCounter counter = GainsThisCombat[creature]!;
        if (counter.Combat != combat)
        {
            counter.Combat = combat;
            counter.Count = 0;
        }
        counter.Count += 1;
    }

    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 「获得枯竭」计数：每次**加层**（首次施加或叠层）记 1 次，减层/衰减不记。
    ///
    /// 作者口径（2026-11-29）：被**魔力花**挡到 0 的加层**也算获得了一次**（与「法力潮汐」
    /// 看修改前意图的口径一致）。因此：
    ///   · **首次施加**走 `BeforeApplied`——`PowerCmd.Apply` 只有原始层数 &gt; 0 才会走到这里，
    ///     哪怕已被魔力花压成 0（此时不会有任何 power 事件，手牌卡面不会自己刷新，
    ///     所以压到 0 时顺手刷一次手牌，法力涌动的段数才会立刻变）；
    ///   · **叠层**走 `BeforePowerAmountChanged`（修改**前**的加层意图，压到 0 也照样记），
    ///     并统一刷一次手牌（正常叠层反正也会被 power 事件再刷一遍，代价可忽略）。
    /// </summary>
    public override Task BeforeApplied(
        Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        RecordGain(target);

        if (amount <= 0m)
        {
            RefreshLocalHand(target);
        }
        return Task.CompletedTask;
    }

    /// <summary>叠层计数（见 <see cref="BeforeApplied"/> 的说明）。</summary>
    public override Task BeforePowerAmountChanged(
        PowerModel power, decimal amount, Creature target,
        Creature? applier, CardModel? cardSource)
    {
        if (power is not DepletionPower) return Task.CompletedTask;
        if (target != Owner) return Task.CompletedTask;
        if (amount <= 0m) return Task.CompletedTask;

        RecordGain(target);
        RefreshLocalHand(target);
        return Task.CompletedTask;
    }

    /// <summary>
    /// 让本地玩家的手牌卡面立即刷新（「法力涌动」的段数读 <see cref="GainCountOf"/>，
    /// 被魔力花挡到 0 时没有 power 事件，不手动刷就会显示旧数字）。
    /// 只影响本地界面；别家玩家获得枯竭时无需刷新。
    /// </summary>
    private static void RefreshLocalHand(Creature owner)
    {
        if (!LocalContext.IsMe(owner)) return;
        if (NCombatRoom.Instance?.Ui.Hand is not { } hand) return;

        foreach (NHandCardHolder holder in hand.ActiveHolders)
        {
            if (GodotObject.IsInstanceValid(holder))
            {
                holder.UpdateCard();
            }
        }
    }

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Decrement(this);
        }
    }
}
