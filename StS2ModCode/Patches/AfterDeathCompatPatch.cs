using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.StS2ModCode.Relics;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 死亡钩子统一分发（0.111 / 0.113+ 双版本签名适配），把本模组「死亡时改状态」的
/// 模型集中到 <see cref="Hook.AfterDeath"/> 上执行：
///   <see cref="TissueCollectionPower"/>（收集组织）、<see cref="CoveredByPaladinPower"/>（护至身后）、
///   <see cref="SachetRelic"/>（香囊击杀记账/寄生虫回血）、<see cref="WantedPosterPower"/>（悬赏令赏金）。
///
/// ## 为什么模型不直接 override AfterDeath
/// 0.113 起 `AbstractModel.AfterDeath` 多了一个 `CardModel? source` 参数（0.111 是 4 参、0.113+ 是
/// 5 参），而 C# 的 override 在**编译期**绑定基类槽位——同一份 dll 不可能同时 override 两个签名
/// （换版本 TypeLoadException）。所以相关模型改用普通方法 <c>HandleDeathHook</c>（逻辑不变），
/// 由本类在运行时找到**当前版本存在的** `Hook.AfterDeath` 统一调用。
///
/// ## 为什么从 AbstractModel.AfterDeath 迁到 Hook.AfterDeath
/// 原实现是 <c>AbstractModel.AfterDeath</c> 的 postfix：对每个监听者的 AfterDeath 调用把我们的
/// Task 写进 `__result`，由引擎的逐监听者 `HookPlayerChoiceContext` await。第三方 mod（藏宝窟/耻辱）
/// 在同一方法上也有兼容补丁并**整体覆盖** `__result`；Harmony 同优先级 postfix 按注册顺序执行，
/// 而两端的注册顺序随 mod 加载顺序变化 → 我们的链会在一端被丢弃（与 2026-11-29 疫病传播分叉同根因）。
/// 链被丢的后果：任务不再被引擎 await，可能晚于校验点执行；尤其 Sachet 的 `_killedThisCombat`
/// 是纯本地记账，一端漏记 → 战后药材掉落两端不一致。
/// 加 Priority.Last 只能赌「没有别的 Last 补丁排在后面」，所以干脆彻底不再经过
/// AbstractModel.AfterDeath 的 `__result`（它是第三方兼容补丁的重灾区）。
///
/// ## 现在的口径（与 <see cref="PlagueSpreadPatch"/> 同一套）
/// - **prefix（Priority.First）**：分发开始前快照 `creature` / `wasRemovalPrevented` /
///   `runState.IterateHookListeners(combatState)` 里属于我们的监听者实例。这是引擎稍后要遍历的
///   同一入口，此刻还没有任何监听者跑过 → 两端拿到的集合一致（引擎仍会对这些实例调用基类 no-op
///   的 AfterDeath 并 InvokeExecutionFinished，互不影响）。
/// - **postfix #1（Priority.First，最先执行）**：此刻 `__result` 还是原版 Hook.AfterDeath 返回的
///   完整分发任务 → 抓进 `__state.OriginalResult`。
/// - **postfix #2（Priority.Last，最后执行）**：`__result = Combine(最终__result, 原版任务, 我们的分发)`。
///   调用方（CreatureCmd.Kill）await 的就是这份组合，所以死亡逻辑一定在下一个 checksum 之前完成；
///   等原版分发跑完也保证「死亡动画/死亡召唤」先结束（与疫病传播同一时序口径）。
/// - 各段用 try/catch 隔离，单个失败只记日志，绝不把死亡处理流程炸掉。
///
/// ## 时序与数据可见性
/// <c>CreatureCmd.Kill</c> 先 await Hook.AfterDeath、之后才 <c>RemoveAllPowersAfterDeath</c>，
/// 所以分发结束时死者身上的 power（疫病层数、灾厄施加者、ReattachPower 等判据）都还在，
/// 与旧实现读到的数据一致。
///
/// ⚠️ 疫病传播**不在本类**（见 <see cref="PlagueSpreadPatch"/>）——不要加回来，会重复传播。
/// </summary>
[HarmonyPatch]
internal static class AfterDeathCompatPatch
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

    /// <summary>一次死亡分发要跑的我们自己的监听者实例（引擎的遍历顺序）。</summary>
    private sealed class DeathPlan
    {
        public Creature Creature = null!;
        public bool WasRemovalPrevented;
        public List<AbstractModel> Listeners = new();
        public Task? OriginalResult;
    }

    /// <summary>
    /// 分发前快照：收集属于本模组的监听者。
    /// 放在最高优先级，保证在任何 prefix 可能跳过原方法之前拿到与引擎一致的集合。
    /// </summary>
    [HarmonyPriority(Priority.First)]
    [HarmonyPrefix]
    private static void Snapshot(IRunState? runState, ICombatState? combatState, Creature? creature,
        bool wasRemovalPrevented, out DeathPlan? __state)
    {
        __state = null;
        try
        {
            if (runState == null || creature == null) return;

            //与 Hook.AfterDeath 的 foreach 同一入口；只留我们自己的类型，
            //其余监听者仍由引擎原样调用（基类 no-op），这里完全不碰。
            List<AbstractModel> listeners = runState.IterateHookListeners(combatState)
                .Where(m => m is TissueCollectionPower or CoveredByPaladinPower or SachetRelic
                    or WantedPosterPower
                    or TrainerMod.Content.Monsters.BeastModel
                    or TrainerMod.Content.Relics.GiantCollar
                    or TrainerMod.Content.Powers.BeastCommandPower
                    or TrainerMod.Content.Powers.ScavengeTrainerPower)
                .ToList();
            if (listeners.Count == 0) return;

            __state = new DeathPlan
            {
                Creature = creature,
                WasRemovalPrevented = wasRemovalPrevented,
                Listeners = listeners
            };
        }
        catch (Exception e)
        {
            //补丁绝不能把死亡流程拖垮：出问题就只是本次不分发。
            __state = null;
            MainFile.Logger.Warn($"[{MainFile.ModId}] 死亡钩子快照失败（本次跳过）: {e.Message}");
        }
    }

    /// <summary>
    /// **最先执行的 postfix**：此刻 `__result` 仍是原版 `Hook.AfterDeath` 返回的完整分发任务
    /// （死亡动画/死亡召唤都在里面），抓进 `__state` 作为等待基准。之后无论第三方 postfix
    /// 怎么替换 `__result`，我们都等得到原版分发真正跑完。
    /// </summary>
    [HarmonyPriority(Priority.First)]
    [HarmonyPostfix]
    private static void CaptureOriginalResult(DeathPlan? __state, ref Task __result)
    {
        if (__state != null) __state.OriginalResult = __result;
    }

    /// <summary>
    /// **最后执行的 postfix**：把「最终 `__result` + 原版分发任务 + 我们的死亡逻辑」组合写回。
    /// 调用方 await 的就是这份组合 → 死亡逻辑一定在下一个校验点之前完成。
    /// </summary>
    [HarmonyPriority(Priority.Last)]
    [HarmonyPostfix]
    private static void Dispatch(DeathPlan? __state, ref Task __result)
    {
        if (__state is { Listeners.Count: > 0 } plan) __result = Combine(__result, plan);
    }

    /// <summary>
    /// 依次等：最终结果（含第三方补丁）、原版分发任务，最后按引擎的监听者顺序跑我们的死亡逻辑。
    /// 同一任务 await 两次无害（已完成任务直接返回）。
    /// 上下文用 Throwing：死亡逻辑都不该请求玩家选择；第三方监听者若在 Apply 链上请求选择
    /// 就抛异常（逐段兜住），避免任务被暂停、拖到校验点之后（与疫病传播同款）。
    /// </summary>
    private static async Task Combine(Task? finalResult, DeathPlan plan)
    {
        if (finalResult != null) await finalResult;
        if (plan.OriginalResult != null && !ReferenceEquals(plan.OriginalResult, finalResult))
            await plan.OriginalResult;

        PlayerChoiceContext choiceContext = new ThrowingPlayerChoiceContext();
        foreach (AbstractModel listener in plan.Listeners)
        {
            try
            {
                switch (listener)
                {
                    case TissueCollectionPower p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case CoveredByPaladinPower p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case SachetRelic r:
                        await r.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case TrainerMod.Content.Monsters.BeastModel p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case TrainerMod.Content.Relics.GiantCollar p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case TrainerMod.Content.Powers.BeastCommandPower p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case TrainerMod.Content.Powers.ScavengeTrainerPower p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                    case WantedPosterPower p:
                        await p.HandleDeathHook(choiceContext, plan.Creature, plan.WasRemovalPrevented);
                        break;
                }
            }
            catch (Exception e)
            {
                //单个模型的失败不允许泄漏（会炸掉死亡处理流程）。
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] 死亡钩子执行失败（{listener.GetType().Name}，本次跳过）: {e.Message}");
            }
        }
    }
}
