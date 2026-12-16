using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 「挽魂」复活的**那 1 点血不计入任何"回血"账本**（作者 2026-10-14 拍板）。
///
/// ## 为什么要抑制
/// 全模组（以及本体 / 第三方）判定"回血"的统一口径是 `Hook.AfterCurrentHpChanged` 的 `delta &gt; 0`
/// —— 瘟疫的「血针」「感染针」「血铠」「瘟疫形态」、瘟疫的「注射器」、吟游的「木马」等都会把这次
/// 1 点治疗记进自己的账。可复活的本质是"把倒下的队友拉起来"，**不是治疗**：
/// 让它去喂"回血累计"类机制等于白送收益（挽魂本来还附带一个额外回合）。
///
/// ## 做法：在**广播层**整条掐掉（而不是逐个监听者加闸）
/// 打 `Hook.AfterCurrentHpChanged` 的前缀，在 <see cref="Suppress"/> 作用域内直接短路返回
/// `Task.CompletedTask` —— 于是**所有**监听者（我们的、本体的、第三方的）都看不到这一次变化，
/// 口径统一，将来新增监听者也**不必**逐个记得加闸。
/// ⚠️ 只在该作用域内生效（作用域之外一行不变）；`delta &lt; 0`（受伤）根本不在窗口内。
///
/// ⚠️ 前缀返回 false 跳过 `async Task` 方法**必须补 `__result`**，否则 `__result` 是 null Task、
/// 调用方一 `await` 就炸（本工程踩过的老坑，见记忆里的 Harmony 三坑之一）。
///
/// ⓘ `CreatureCmd.Heal` 的复活处理（HP / `IsDead` / 起身动画 / 治疗特效）全在它**自己内部**，
///   不经过这个钩子 —— 所以掐掉广播只影响"谁被通知到"，复活本身一点不受影响。
/// </summary>
internal static class SoulRecallHealSuppression
{
    private static int _depth;

    /// <summary>当前是否处于"这次回血不计入"的窗口内。</summary>
    internal static bool Active => _depth > 0;

    /// <summary>`using` 作用域内，`Hook.AfterCurrentHpChanged` 的广播被整条跳过。</summary>
    internal static IDisposable Suppress() => new Scope();

    private sealed class Scope : IDisposable
    {
        internal Scope() => _depth++;

        public void Dispose() => _depth = Math.Max(0, _depth - 1);
    }
}

/// <summary>
/// 把上面的抑制接到引擎的广播口上（前缀短路，<c>ref Task __result</c> 见类注释）。
///
/// ⚠️ **必须 `Priority.VeryLow`**（2026-12-08 与 YUICore 同装的卡死排查结论）：
/// YUICore 的 `HookPendingRelicTriggerDrainPatch` 给 Hook **所有** public static Task 方法成对挂了
/// 带 `__state` 的 prefix/postfix。如果我们的 skip-prefix 先跑并返回 false，Harmony 会跳过排在后面的
/// prefix（YUI 的 Begin 不执行），但它的 postfix 照跑 → 拿到 null `__state` → NRE 打死回合循环。
/// 降到最低常规优先级后，所有默认优先级的 prefix 都先执行，再轮到我们跳过。
/// 完整事故事实见 <c>Patches/AfterBlockClearedSafeDispatchPatch</c> 的类注释（第 3 条）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCurrentHpChanged))]
internal static class SoulRecallHealSuppressionPatch
{
    [HarmonyPrefix]
    [HarmonyPriority(Priority.VeryLow)]
    private static bool Prefix(ref Task __result)
    {
        if (!SoulRecallHealSuppression.Active) return true;

        __result = Task.CompletedTask;
        return false;
    }
}
