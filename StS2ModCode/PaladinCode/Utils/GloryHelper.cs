using System;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Utils;

/// <summary>
/// 荣耀增减的**唯一出口**。
///
/// 设计稿：基础范围 ±3，且上下限可以**分别**被改写——
///   · 「至高无上」翻倍上下限；
///   · 「神圣之躯」上限 +2；
///   · 「堕落之魂」下限 -7。
/// 上下限**不是 power**：它挂在玩家自己身上的一份战斗内数据里（<see cref="GloryLimits"/>，
/// BaseLib 的 SpireField，按 CombatState 作用域——换一场战斗自动回到默认 ±3）。
/// 所以打出「至高无上」等牌只是改这份数值，不需要额外挂任何 power。
///
/// 所有"获得/失去荣耀"都必须走 <see cref="AddAsync"/>：
///   · 源头先钳一次范围，第一次施加也安全（GloryPower 首次施加时还不是监听者）；
///   · 实际获得的层数累加到 <see cref="GloryGainedPower"/>（本场统计）。
/// </summary>
public static class GloryHelper
{
    /// <summary>一名玩家本场战斗的荣耀上下限（默认 ±3）。</summary>
    internal sealed class GloryLimits
    {
        /// <summary>这份上下限属于哪场战斗；换场自动失效（等价于原 power 的随战斗清除）。</summary>
        public ICombatState? CombatState;

        /// <summary>上限。</summary>
        public int Cap = GloryPower.DefaultCap;

        /// <summary>下限的绝对值（默认 3，即下限 -3）。</summary>
        public int Floor = GloryPower.DefaultCap;
    }

    private static readonly SpireField<Creature, GloryLimits> LimitsField = new(_ => null);

    private static GloryLimits Limits(Creature owner)
    {
        ICombatState? combatState = owner.CombatState;
        GloryLimits? limits = LimitsField[owner];

        // 新实例 / 换了一场战斗 → 回到默认 ±3。
        if (limits == null || (limits.CombatState != null && limits.CombatState != combatState))
        {
            limits = new GloryLimits { CombatState = combatState };
            LimitsField[owner] = limits;
        }
        // 开战前写入（CombatState 还拿不到）的限制，归到接下来这场战斗。
        else if (limits.CombatState == null && combatState != null)
        {
            limits.CombatState = combatState;
        }

        return limits;
    }

    /// <summary>当前荣耀上限（默认 3）。</summary>
    public static int Cap(Creature owner) => Limits(owner).Cap;

    /// <summary>当前荣耀下限的绝对值（默认 3，即下限 -3）。</summary>
    public static int Floor(Creature owner) => Limits(owner).Floor;

    /// <summary>
    /// 增加/减少荣耀（delta 带符号），自动钳到 [-Floor, Cap]。
    /// 走 PowerCmd.Apply，因此会正常广播 AfterPowerAmountChanged（「还击」靠它触发）。
    /// </summary>
    public static async Task AddAsync(
        PlayerChoiceContext choiceContext, Creature owner, int delta, Creature? applier, CardModel? cardSource)
    {
        if (delta == 0) return;

        int current = owner.GetPower<GloryPower>()?.Amount ?? 0;
        int applied = Math.Clamp(current + delta, -Floor(owner), Cap(owner)) - current;

        if (applied != 0)
        {
            await PowerCmd.Apply<GloryPower>(choiceContext, owner, applied, applier, cardSource);
        }

        // 记录"本场战斗中获得过的荣耀总层数"（只记实际获得的正向层数）。
        if (applied > 0)
        {
            await PowerCmd.Apply<GloryGainedPower>(
                choiceContext, owner, applied, applier, cardSource, silent: true);
        }
    }

    /// <summary>提高/降低荣耀上限（「至高无上」「神圣之躯」「圣光庇佑」）。不挂 power。</summary>
    public static void AddCap(Creature owner, int delta)
    {
        if (delta == 0) return;
        Limits(owner).Cap += delta;
        owner.GetPower<GloryPower>()?.RefreshRange();
    }

    /// <summary>
    /// 提高/降低荣耀下限（传正数 = 下限更低，例如 +7 让 -3 变成 -10）。不挂 power。
    /// </summary>
    public static void AddFloor(Creature owner, int delta)
    {
        if (delta == 0) return;
        Limits(owner).Floor += delta;
        owner.GetPower<GloryPower>()?.RefreshRange();
    }
}
