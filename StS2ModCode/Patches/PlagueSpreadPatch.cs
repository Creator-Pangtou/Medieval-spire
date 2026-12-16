using PlagueFx = MedievalSpire.CardEffects.CyanPlague.Entry;
using System;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 疫病死亡传播的**唯一**派发点：整轮 <see cref="Hook.AfterDeath"/> 分发结束后统一结算一次。
///
/// ## 为什么不再挂在「死者自己那只 PlaguePower 的 AfterDeath」上
/// 旧实现走 <see cref="AfterDeathCompatPatch"/>（`AbstractModel.AfterDeath` 的 postfix）：
/// 判断 `__instance is PlaguePower` 后把我们的 Task 链进 `__result`。它有两个第三方依赖：
///   1. 死者的 PlaguePower 必须出现在引擎的监听者列表里；
///   2. 那次调用的 `__result` 链必须存活到调用方。
/// 玩家反馈「装了藏宝窟/耻辱后疫病传播导致联机不同步」的根因就在 2：第三方 mod 也在
/// `AbstractModel.AfterDeath` 上挂了兼容补丁并**整体覆盖** `__result`。Harmony 的后置补丁按
/// **应用顺序**执行，而两端 mod 加载顺序不一定相同 → 谁最后覆盖谁就不一定 → 我们的链在
/// 一端被丢掉、另一端保留。2026-11-29 双方日志已验证：checksum 129 的 LOCAL/REMOTE 转储
/// 逐字节一致，**唯一**差异是两只存活幻影园丁身上有没有 `PLAGUE_POWER 3`。
///
/// ## 现在的口径
/// - **prefix**（最高优先级）：在分发前快照死者身上的疫病层数（分发过程中 power 可能被移除/改动）；
/// - **两个 postfix**：
///   1. `Priority.First`（最先执行）：把**原版方法自己返回的 Task** 抓在 `__state` 里。
///      Harmony 的 postfix 按优先级**降序**执行（`PatchSorter`/`PriorityComparer`：
///      `-priority.CompareTo(...)`，同优先级按注册 index 升序），所以此刻 `__result` 还是
///      原版 `Hook.AfterDeath` 的完整分发任务；
///   2. `Priority.Last`（最后执行）：把「最终 `__result` + 原版分发任务 + 疫病传播」组合后写回
///      `__result`。`CreatureCmd.Kill` 会 await 最终结果 → 传播一定在下一个 checksum 之前完成。
///   传播**执行时**才枚举 `combatState.Creatures` 取目标（保持"死亡途中召唤出来的敌人也继承疫病"），
///   但等待的是**原版分发任务**，所以召唤（如精英寄生体的 4 只扭动虫）在两端都已完成。
/// - 传播内部用 `ThrowingPlayerChoiceContext`（不可暂停），避免第三方监听者在 Apply 链上
///   请求玩家选择把传播拆到校验点两侧。
///
/// ## 2026-12-10 联机分叉（checksum 239"After enemy turn start"）
/// 事故：精英寄生体（PhrogParasiteElite）在敌方回合开始被毒死。它的 `InfestedPower.AfterDeath`
/// 会先 `await Cmd.CustomScaledWait(deathAnimLength, …)` 再**在分发途中召唤 4 只扭动虫**。
/// 我们原先只在 `Priority.Last` 的 postfix 里链到 `__result` 末尾——但同局第三方（藏宝库/耻辱）
/// 也在 `Hook.AfterDeath` 上处理 `__result`，且两端 mod 加载顺序不同 → 一端最终 `__result`
/// 在召唤完成**之前**就结束（host：`plague-spread targets=0`），另一端在召唤**之后**
/// （remote：`targets=4`）→ 4 只扭动虫身上有没有疫病 13 分叉。
/// 修法：不再信任被第三方改过的最终 `__result` 的时机——用 `Priority.First` 的 postfix
/// 抓住**原版分发任务**（召唤/动画都在里面），传播等它完成。语义保持"召唤物继承疫病"，
/// 且两端一致；最终 `__result` 仍然把第三方任务也 await 掉，不丢他们的工作。
///
/// 历史：2026-11-29 的联机分叉（checksum 129）也是第三方 mod 在死亡链上覆盖 `__result`
/// 导致传播链被丢掉——那次改用"整轮分发后统一结算"绕开了"死者自己那只 power 是否还在
/// 监听列表里"的依赖；本次进一步**锚定原版分发任务**，不再依赖任何人改过的返回值时序。
///
/// ⚠️ 本补丁在 0.113+（6 参，带 `CardModel? source`）与 0.111（5 参）上都能挂：方法签名在
/// 运行时解析，prefix/postfix 只声明两个版本都存在的同名参数（`combatState`/`creature`/
/// `wasRemovalPrevented`），Harmony 按名字绑定。
/// ⚠️ 不要恢复 <see cref="AfterDeathCompatPatch"/> 里的 PlaguePower 分支——会重复传播。
/// </summary>
[HarmonyPatch]
internal static class PlagueSpreadPatch
{
    private static MethodBase? TargetMethod()
    {
        Type t = typeof(Hook);

        //0.113+：AfterDeath(IRunState, ICombatState?, Creature, CardModel?, bool, float)
        MethodBase? withSource = AccessTools.Method(t, "AfterDeath", new[]
        {
            typeof(IRunState), typeof(ICombatState), typeof(Creature),
            typeof(CardModel), typeof(bool), typeof(float)
        });
        if (withSource != null) return withSource;

        //0.111：AfterDeath(IRunState, ICombatState?, Creature, bool, float)
        return AccessTools.Method(t, "AfterDeath", new[]
        {
            typeof(IRunState), typeof(ICombatState), typeof(Creature), typeof(bool), typeof(float)
        });
    }

    /// <summary>
    /// 一次死亡传播的计划：**分发开始前**定死的层数 + combatState + 抓到的原版分发任务。
    /// 目标集合仍在传播执行时枚举（保持"死亡途中召唤出来的敌人也继承疫病"）。
    /// </summary>
    private sealed class SpreadPlan
    {
        public int Plague;
        public ICombatState? CombatState;
        public Task? OriginalResult;
        public required Creature Source;
    }

    /// <summary>
    /// 分发前快照：死亡被阻止（复生等）、非敌方、或身上没有疫病时记 null（不传播）。
    /// 放在最高优先级，保证在任何 prefix 可能跳过原方法之前拿到数据。
    /// </summary>
    [HarmonyPriority(Priority.First)]
    [HarmonyPrefix]
    private static void Snapshot(ICombatState? combatState, Creature creature, bool wasRemovalPrevented,
        out SpreadPlan? __state)
    {
        __state = null;
        try
        {
            if (wasRemovalPrevented) return;
            if (creature.Side != CombatSide.Enemy) return;
            if (creature.GetPower<PlaguePower>() is not { Amount: > 0 } plague) return;

            __state = new SpreadPlan { Source = creature, Plague = plague.Amount, CombatState = combatState };
        }
        catch (Exception e)
        {
            //补丁绝不能把死亡流程拖垮：出问题就只是这一次不传播。
            __state = null;
            MainFile.Logger.Warn($"[{MainFile.ModId}] 疫病传播快照失败（本次不传播）: {e.Message}");
        }
        if (__state != null) PlagueFx.Start(creature);
    }

    /// <summary>
    /// **最先执行的 postfix**（Harmony postfix 按优先级降序执行）：此刻 `__result` 仍是
    /// 原版 `Hook.AfterDeath` 返回的完整分发任务——把它抓进 `__state`，作为传播的等待基准。
    /// 之后无论第三方 postfix 怎么替换 `__result`，我们等待的都是这份原版任务（死亡动画、
    /// 死亡召唤都在里面完成）。
    /// </summary>
    [HarmonyPriority(Priority.First)]
    [HarmonyPostfix]
    private static void CaptureOriginalResult(SpreadPlan? __state, ref Task __result)
    {
        if (__state != null) __state.OriginalResult = __result;
    }

    /// <summary>
    /// **最后执行的 postfix**：把「最终 `__result` + 原版分发任务 + 疫病传播」组合后写回。
    /// 调用方（`CreatureCmd.Kill`）await 的就是这份组合结果，所以传播一定在下一个 checksum 前完成；
    /// 传播的目标在运行时枚举（死亡途中召唤出来的敌人**会**继承疫病），但等原版分发跑完后才枚举，
    /// 两端看到的目标集合一致。
    /// </summary>
    [HarmonyPriority(Priority.Last)]
    [HarmonyPostfix]
    private static void Spread(SpreadPlan? __state, ref Task __result)
    {
        if (__state is not { Plague: > 0 } plan || plan.CombatState == null) return;

        __result = Combine(__result, plan.OriginalResult, plan);
        PlagueFx.TrackDeath(plan.Source, __result);
    }

    /// <summary>
    /// 依次等：最终结果（含第三方补丁）、原版分发任务（含死亡召唤/动画），最后执行传播。
    /// 同一任务 await 两次无害（已完成任务直接返回）。
    /// </summary>
    private static async Task Combine(Task? finalResult, Task? originalResult, SpreadPlan plan)
    {
        if (finalResult != null) await finalResult;
        if (originalResult != null && !ReferenceEquals(originalResult, finalResult))
            await originalResult;

        if (plan.CombatState is { } combatState)
            await PlaguePower.SpreadAfterDeath(combatState, CombatSide.Enemy, plan.Plague);
    }
}
