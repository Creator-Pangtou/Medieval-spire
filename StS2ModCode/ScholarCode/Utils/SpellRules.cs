using System;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Utils;

/// <summary>
/// 「法术」词条的**全局口径**——为「抄录」这种给**任意卡牌**临时添加法术词条的效果服务。
///
/// 学者自己的法术牌都继承 <see cref="Cards.ScholarCard"/>，透支/枯竭/高亮在那边处理；
/// 但抄录可以把法术词条挂到本体卡上，那些卡没有 ScholarCard 的代码路径，所以：
///   · <see cref="IsSpell"/>：只看关键词（CardModel.Keywords，含本卡添加的），
///     学者牌和抄录牌同一判据；
///   · <see cref="IsDepleted"/>：拥有者身上有没有枯竭层数；
///   · <see cref="NeedsOverdraft"/>：可透支的提示条件（手牌高亮用）；
///   · **透支快照**：资源校验（HasEnoughResourcesFor）时记录「出牌前能量 / 真实费用」，
///     出牌后由 <see cref="Powers.OverdraftWatchPower"/> 换算成枯竭层数。
///     学者牌原本用自己的字段记这份快照，这条路只给**非 ScholarCard 的法术**兜底。
///
/// ⚠️ 法力机制已于 2026-11-29 整体删除：法术现在只吃能量，能量不足的差额照旧转枯竭。
///
/// ⚠️ 枯竭拦截走 `Patches/SpellKeywordPatches` 的 CardModel.CanPlay 后置补丁，
/// 不依赖 ScholarCard；hover 也由同文件的 CardModel.get_HoverTips 补丁统一挂。
/// </summary>
public static class SpellRules
{
    /// <summary>一次出牌前的能量/费用快照（非 ScholarCard 的法术专用）。</summary>
    private sealed class Snapshot
    {
        public int EnergyBefore = -1;
        public int Cost = -1;

        /// <summary>已由 `SpendResources` 前缀锁定：之后的手牌 UI / 第三方复查不许覆盖。</summary>
        public bool Locked;
    }

    /// <summary>出牌前的透支快照：需付差额（费用 − 出牌前能量）。</summary>
    public readonly struct OverdraftSnapshot
    {
        public int Overdraft { get; init; }
        public int EnergyBefore { get; init; }
    }

    private static readonly SpireField<CardModel, Snapshot> Snapshots = new(_ => null);

    /// <summary>这张牌当前是否带「法术」词条（包括抄录临时添加的）。</summary>
    public static bool IsSpell(CardModel card)
        => card.Keywords.Contains(ScholarKeywords.Spell);

    /// <summary>拥有者是否处于枯竭状态（≥1 层）。</summary>
    public static bool IsDepleted(CardModel card)
        => card.Owner?.Creature?.GetPower<DepletionPower>() is { Amount: > 0 };

    /// <summary>
    /// 手牌高亮口径：是法术、没被枯竭锁住、且真实费用高于当前能量
    /// （打出去会吃枯竭）。
    ///
    /// 已经处于枯竭时：普通法术**打不出来**（不提示），但**无视枯竭**的法术
    /// （奥术新星）仍可打出、透支也仍会继续叠枯竭 → 照样要提示
    /// （2026-11-29 作者报「奥术新星能打了但没有紫色高亮」）。
    /// </summary>
    public static bool NeedsOverdraft(CardModel card)
    {
        if (!IsSpell(card)) return false;
        if (card.Owner?.PlayerCombatState is not { } playerState) return false;
        if (IsDepleted(card) && !IgnoresDepletionLock(card)) return false;

        int cost = Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));
        return cost > playerState.Energy;
    }

    /// <summary>
    /// 这张牌可以无视枯竭锁定（奥术新星）：枯竭状态下仍可打出、透支仍会继续加枯竭，
    /// 所以「会吃枯竭」的紫色描边照常给。
    /// </summary>
    private static bool IgnoresDepletionLock(CardModel card)
        => card is ScholarCard { IgnoresDepletion: true };

    /// <summary>
    /// 资源校验那一刻快照「出牌前能量 / 真实费用」（只对非 ScholarCard 的法术）。
    /// 已被 `SpendResources` 锁定时不覆盖——扣完能量后的 UI 复查会把值写成扣除后的能量，
    /// 导致凭空多算枯竭（2026-12-01 作者实机）。
    /// </summary>
    internal static void Capture(CardModel card)
    {
        Snapshot snapshot = Snapshots[card] ??= new Snapshot();
        if (snapshot.Locked) return;
        CaptureCore(card, snapshot);
    }

    /// <summary>
    /// **出牌瞬间**（`CardModel.SpendResources` 前缀，扣能量之前）的快照并锁定。
    /// 锁到 `ConsumeOverdraft` 消费为止，期间任何复查都不许改。
    /// </summary>
    internal static void CaptureAtSpend(CardModel card)
    {
        Snapshot snapshot = Snapshots[card] ??= new Snapshot();
        CaptureCore(card, snapshot);
        snapshot.Locked = true;
    }

    private static void CaptureCore(CardModel card, Snapshot snapshot)
    {
        if (card.Owner?.PlayerCombatState is not { } playerState) return;

        snapshot.EnergyBefore = playerState.Energy;
        snapshot.Cost = Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));
    }

    /// <summary>取出并清空快照，返回需付差额。</summary>
    internal static OverdraftSnapshot ConsumeOverdraft(CardModel card)
    {
        Snapshot? snapshot = Snapshots[card];
        if (snapshot is null || snapshot.EnergyBefore < 0 || snapshot.Cost < 0)
        {
            return new OverdraftSnapshot();
        }

        var result = new OverdraftSnapshot
        {
            Overdraft = Math.Max(0, snapshot.Cost - snapshot.EnergyBefore),
            EnergyBefore = snapshot.EnergyBefore,
        };
        snapshot.EnergyBefore = -1;
        snapshot.Cost = -1;
        snapshot.Locked = false;
        return result;
    }
}
