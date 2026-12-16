using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 防御补丁：<c>Hook.AfterBlockCleared</c> 改成"安全派发"，任何监听者出错都不再打死回合循环。
///
/// 背景（三次真实卡死事故）：
///  1. 2026-10-11 联机卡死：死尸跳过 AfterBlockCleared 时 prefix 返回 false 却没定 `__result`，
///     RitsuLib 的生命周期 postfix 拿到 null Task 直接炸 → 回合循环死掉。→ 所以**跳过分支必须在
///     prefix 里就把 `__result` 写成 Task.CompletedTask**。
///  2. 2026-12-03 单机 THE_OBSCURA 卡死（玩家日志 `Combat #13/#14 turn loop died`）：
///     幻象爪牙 Parafright 死亡后靠 IllusionPower 留在战斗列表，敌方回合开始时
///     `Hook.AfterBlockCleared` 派发抛 NullReferenceException，栈顶就是本方法（Mono 会折叠 async
///     帧，看不到具体监听者）。我们自己的模型没有这个钩子的重写 → 是别的模组的监听者在这个钩子里
///     返回 null Task / 抛异常。原版派发没有任何隔离：一个监听者炸 = 整个战斗永久卡死。
///  3. **2026-12-08 与 YUICore 同装：新开一局进第一场战斗 `turn loop died`，连牌都抽不出来**
///     （`Hook.AfterBlockCleared_Patch3` ← `CombatManager.StartTurn` ← `StartCombatInternal` 的 NRE）。
///     根因：YUICore 的 `HookPendingRelicTriggerDrainPatch` 用 `TargetMethods` 给 **Hook 所有
///     public static Task 方法** 成对挂了带 `__state` 的 prefix/postfix（Begin/Complete）。我们的
///     skip-prefix 与它同为默认优先级、注册更早 → 先返回 false → **Harmony 会跳过排在后面的
///     prefix**，YUI 的 Begin 没跑，但它的 postfix 照跑，拿到 null `__state` 调
///     `Restore(null)` → NRE → 回合循环死。
///     ⇒ 本 prefix 降到 `Priority.VeryLow`：让所有常规优先级（默认 400）的 prefix 先跑，
///     再执行我们的跳过。**不要再改回默认优先级**——同款 skip-prefix
///     （见 SoulRecallHealSuppression）也按这个口径处理。
///
/// 现状：这里**整段接管**原版派发（prefix 返回 false），语义与 0.111/0.113/0.114 原版一致：
///  - 战斗已结束/正在结束（`IsOverOrEnding && !IsStarting`）时什么都不做；
///  - 死尸不派发（沿用旧补丁：死尸的格挡已无意义，且历史上正是死尸路径引发卡死）；
///  - 逐个监听者：null 跳过、`AfterBlockCleared` 返回 null Task 按已完成处理、
///    任务异常 / `InvokeExecutionFinished` 异常都就地隔离并打日志点名 **模型 Id**，
///    派发继续跑完 —— 单个坏模组不再能卡死战斗，下次日志还能直接看到凶手。
///  - `OperationCanceledException` 一律放行：那是战斗拆除的正常路径，吞掉会破坏 teardown。
///
/// 注意：prefix 返回 false 会跳过**之后**注册的前缀；RitsuLib 等挂在同一钩子上的 postfix 仍会执行
/// （Harmony 规则），生命周期事件不受影响。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterBlockCleared), new[] { typeof(ICombatState), typeof(Creature) })]
internal static class AfterBlockClearedSafeDispatchPatch
{
    [HarmonyPrefix]
    [HarmonyPriority(Priority.VeryLow)]
    private static bool DispatchSafely(ICombatState combatState, Creature creature, ref Task __result)
    {
        __result = DispatchAsync(combatState, creature);
        return false;
    }

    /// <summary>
    /// 兜底：只要 `__result` 还是 null 就补一个已完成 Task —— 不限于死尸，别的模组跳过本方法时同样兜住。
    /// （postfix 的执行顺序由各模组优先级决定，不受我们控制。）
    /// </summary>
    [HarmonyPostfix]
    private static void EnsureResult(ref Task __result)
    {
        if (__result is null) __result = Task.CompletedTask;
    }

    private static async Task DispatchAsync(ICombatState combatState, Creature creature)
    {
        // 与原版 IterateCombatHookListeners 的守卫同口径：
        // 0.114 是 ShouldSkipCombatEffect，0.111/0.113 是 IsOverOrEnding && !IsStarting，语义相同。
        if (CombatManager.Instance.IsOverOrEnding && !CombatManager.Instance.IsStarting) return;
        if (combatState is null || creature is null) return;

        // 死尸不参与"格挡被清除"广播（原版死尸即使收到也是基类 no-op，跳过不影响行为）。
        if (creature.IsDead) return;

        try
        {
            foreach (AbstractModel model in combatState.IterateHookListeners())
            {
                if (model is null) continue;

                try
                {
                    Task task = model.AfterBlockCleared(creature);
                    if (task is null)
                    {
                        MainFile.Logger.Warn(
                            $"[{MainFile.ModId}] AfterBlockCleared：监听者 {Describe(model)} 返回了 null Task，已按已完成继续派发（否则 await null 会打死回合循环）。");
                    }
                    else
                    {
                        await task;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw; // 战斗拆除的正常取消，必须放行。
                }
                catch (Exception e)
                {
                    MainFile.Logger.Warn(
                        $"[{MainFile.ModId}] AfterBlockCleared：监听者 {Describe(model)} 抛出异常，已隔离并继续派发（不会卡死战斗）：{e}");
                }

                try
                {
                    model.InvokeExecutionFinished();
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception e)
                {
                    MainFile.Logger.Warn(
                        $"[{MainFile.ModId}] AfterBlockCleared：监听者 {Describe(model)} 的 InvokeExecutionFinished 抛出异常，已忽略：{e.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            // 枚举本身炸了（例如某个模型的 Contains 求值抛异常）：同样不能让它打死回合循环。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] AfterBlockCleared：监听者枚举失败，本次派发提前结束（不会卡死战斗）：{e}");
        }
    }

    /// <summary>取模型的可读标识；Id 取值本身也可能因模型状态异常而抛，兜住。</summary>
    private static string Describe(AbstractModel model)
    {
        try
        {
            return $"{model.GetType().Name}({model.Id.Entry})";
        }
        catch
        {
            return model.GetType().Name;
        }
    }
}
