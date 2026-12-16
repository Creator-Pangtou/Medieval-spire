using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 一同狂想（Together Rhapsody）—— 「狂潮」打出后挂在**打出者**身上的标记。
/// 效果只有一条：**场上任何一名玩家身上有这个 power 时，所有玩家的狂想曲段数共用同一份计数**
/// （平时各长各的，口径在 <see cref="Cards.Rhapsody"/> 的 <c>CountRhapsodyPlays</c> 里）。
///
/// ## 为什么判据是"任一玩家有"，而不是"给每个玩家各挂一份"
///  · 卡面文字写的是"打出这张牌时，获得一同狂想 power"（挂在打出者身上）；
///  · 效果本身是全队共享的 —— 判据放"任一玩家"就与"挂给谁"解耦：谁打的都算全队。
///
/// ## 多人（lockstep）安全
/// 判据读的是战斗状态里所有玩家生物身上的 power，两端一致；
/// 计数读的是 `CombatManager.Instance.History`（端到端一致的战斗历史），不引入任何新随机。
///
/// ⚠️ 图标按 entry 推导：`images/powers/together_rhapsody_power.png`（缺失静默回退占位图）。
/// </summary>
public sealed class TogetherRhapsodyPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Single：纯标记，重复打出「狂潮」不叠层（效果本来就是布尔的）。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>本场战斗是否处于"一同狂想"状态（任一玩家身上有这个 power）。</summary>
    public static bool IsActiveIn(ICombatState? combatState)
        => combatState is not null
           && combatState.PlayerCreatures.Any(c => c.GetPower<TogetherRhapsodyPower>() is not null);
}
