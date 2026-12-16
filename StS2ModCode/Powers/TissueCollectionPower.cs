using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 收集组织（Tissue Collection）：每当一个至少带有 10 层疫病的敌人死亡时，
/// 获得等同层数（2/升级 3）的最大生命值。**不限触发次数**（爪牙不计数，见下）。
///
/// 在 AfterDeath 中判断（死亡瞬间检查疫病层数）——AfterDeath 在 Kill 内广播
/// （Hook.cs:450 直接遍历 runState.IterateHookListeners，无 IsOverOrEnding 守卫），
/// **保证最后一个敌人死亡（战斗结束）时也能生效**（不依赖 AfterSideTurnEndLate——
/// 其钩子会在战斗结束（IsEnding）时被守卫短路）。
///
/// **两道过滤**：
///  ① **爪牙不收集**（<see cref="Creature.IsSecondaryEnemy"/>，即身上挂着本体
///     <c>MinionPower</c> 那类"我是本体的小弟"标记的）——它们不该按敌人计数；
///  ② **"假死"不算**（2026-10-03 补，见下）——会**接回去复活**的分段怪，死亡只是状态切换。
///
/// 【为什么有 ②：千足虫的无限触发】千足虫（<c>Decimillipede</c>）的三个分段是**各自独立的
/// <c>MonsterModel</c>**、身上**没有** `MinionPower` ✗，所以 ① 挡不住它们：
/// 每个分段死后走 <c>DEAD_MOVE → REATTACH_MOVE → ReattachPower.DoReattach()</c> 自行复原，
/// **每复原一次、再被杀死就再广播一次 <c>AfterDeath</c>** → 收集组织反复触发。
/// 正确判据是引擎自己那个：<c>ShouldOwnerDeathTriggerFatal()</c>（本体「斩杀」词条、
/// 本模组「炼化/悬赏」同款）——<c>ReattachPower</c> 覆写为"其余分段是否都已死"，
/// 于是只有**最后一只分段**才为 true ✓，正好等于设计稿的"只有击杀最后一只才触发"。
///
/// 顺带：AfterDeath 的广播点在 <c>RemoveAllPowersAfterDeath</c> **之前**，
/// 所以死亡瞬间 powers 还在，<c>IsSecondaryEnemy</c> 与疫病层数都读得到。
/// </summary>
public sealed class TissueCollectionPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>死亡者需要达到的疫病层数阈值。</summary>
    private const int _minPlague = 10;

    /// <summary>
    /// 任意生物死亡时：敌人 + 死亡瞬间身上疫病 ≥10 层 → 获得最大生命值。
    /// AfterDeath 广播在 RemoveAllPowersAfterDeath 之前（CreatureCmd.cs:518 → 530），
    /// 死亡者的 powers 仍在，可安全读取疫病层数。
    ///
    /// **没有"每场战斗最多 N 次"的上限**（2026-09-24 去掉）：爪牙不计数、
    /// 多段怪只有本体算一次之后，触发次数天然被"真正死掉的敌人数"卡住，
    /// 再压一层上限只是徒增记账。原先的计数器（<c>InitInternalData</c> 里的 Data）随之删除。
    /// </summary>
    internal async Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature, bool wasRemovalPrevented)
    {
        //死亡被阻止（如复生效果）不收集。
        if (wasRemovalPrevented) return;
        //只收集敌方角色死亡。
        if (creature.Side != CombatSide.Enemy) return;

        //爪牙不收集（见类注释）。
        if (creature.IsSecondaryEnemy) return;

        //「真死」才算：有些怪的死亡只是状态切换、之后会**接回去复活**——
        //典型是千足虫（Decimillipede）的三个分段：身上挂着本体 `ReattachPower`，
        //死后走 DEAD_MOVE → REATTACH_MOVE 自行复原，于是**每一次死亡都广播 AfterDeath**，
        //按"敌人死亡"计数就会反复触发（玩家报过"无限触发"）。
        //判据用引擎自己的：`ShouldOwnerDeathTriggerFatal()`（本模组「炼化」「悬赏」同款口径，
        //即本体「斩杀」词条用的那个）——`ReattachPower` 覆写为"其余分段是否都已死"，
        //所以只有**最后一只分段**才返回 true ✓ 正好是"只有击杀最后一只千足虫才触发"。
        //⚠️ 必须在 AfterDeath 里判：这里 powers 还在（广播点在 RemoveAllPowersAfterDeath 之前），
        //   否则读不到 ReattachPower。
        if (!creature.Powers.All(power => power.ShouldOwnerDeathTriggerFatal())) return;

        //死亡瞬间判断疫病层数（≥10 层才收集）。
        if (creature.GetPower<PlaguePower>() is not { } plague || plague.Amount < _minPlague) return;

        await CreatureCmd.GainMaxHp(Owner, Amount);
    }
}
