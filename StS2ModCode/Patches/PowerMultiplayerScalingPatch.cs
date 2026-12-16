using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 「卡面写几层就给几层」—— 挂起引擎在多人模式下对**敌人**的状态层数自动缩放。
///
/// ## 引擎行为（2026-10-14 逐行核实，反编译源 `PowerCmd.Apply` 第 472001 行）
/// <code>
/// if (combatState.Players.Count > 1 &amp;&amp; (target.IsPrimaryEnemy || target.IsSecondaryEnemy) &amp;&amp; power.ShouldScaleInMultiplayer)
///     modifiedAmount = power.GetScaledAmountForMultiplayer(combatState, applier, modifiedAmount, target, cardSource);
/// </code>
/// 三条判据里**没有"施加者是谁"** —— 只要目标在敌方、且这个 power 开了开关，就乘上去。
/// 默认实现 = `amount × 玩家数 × MultiplayerScalingModel.GetMultiplayerScaling(遭遇, 幕)`
/// （幕系数：第 1 幕 ×1.1 / 第 2 幕 ×1.2 / 第 3 幕 ×1.2 / Boss ×1.3）。
/// 开关默认 false，本体只有 10 个 power 打开，本模组**只碰到两个**：
///   · `RegenPower`（再生，本体）—— 「疗愈之雨」会给**所有存活生物**（含敌人）挂，敌人白拿更多层；
///   · `LubricatePower`（润滑，本模组，**照抄原版滑溜 `SlipperyPower`** 的写法，缩放也一并抄了）——
///     「抹油针」可对敌人使用。
/// 开关的本意是"**敌人给自己挂**时按人数放大"（滑溜就是 Inklet 这类怪 `AfterAddedToRoom` 自己挂的），
/// 但判据实现成只看目标 → 玩家卡牌打过去的层数也会被放大，与卡面文字不符（静默的数值错误）。
///
/// ⓘ 顺带查到引擎**自己就不自洽**：叠加路径 `PowerCmd.ModifyAmount`（已存在的 power 再加层）
/// **不做缩放** —— 所以原版的实际行为是"第一次挂到敌人身上被放大、第二次不放大"。
/// 本补丁让两条路径都精确等于卡面值。
///
/// ## 用法（只在本模组自己的卡里、只包住那一次 Apply）
/// <code>
/// using (PowerMultiplayerScaling.Suppress&lt;RegenPower&gt;())
/// {
///     await PowerCmd.Apply&lt;RegenPower&gt;(choiceContext, creature, DynamicVars["RegenPower"].BaseValue, Owner.Creature, this);
/// }
/// </code>
/// 挂起窗口内返回的**就是传进去的那个 amount**（层数修正钩子已经算完，只是不乘那一步）——
/// 不做任何除法反推，所以没有十进制精度问题（先前的除回去方案会得到 4.000000000000000000000000001）。
///
/// ## 为什么挂在 `PowerModel` 上
/// * 只挂**一个调用点**：`GetScaledAmountForMultiplayer` 全工程只有 `PowerCmd.Apply` 一处调用（已 grep 核实）。
/// * 必须挂**声明该方法的类**：`RegenPower` 自己没覆写这个方法（只开了开关）→ 实际执行的是基类实现，
///   挂基类才拦得到（本工程的老坑：虚调用直接进覆写体，挂基类的补丁不会被调用）。
///   ⚠️ 反过来说：**自己覆写了这个方法的 power，本补丁管不着** —— 例如本模组的 `LubricatePower`，
///   它在覆写体里自己问一句 <see cref="PowerMultiplayerScaling.IsSuppressed"/>。
/// * 没挂起时**一行不碰**：prefix 直接放行原逻辑；挂起中也只对挂起的那种 power 类型生效。
///
/// ## 多人（lockstep）安全
/// 挂起窗口是本模组卡牌 `OnPlay` 内部的一段代码，两端各跑一遍同样的序列 → 结果一致（没有新的不确定性）。
/// 挂起状态是**进程内**的栈，`using` 保证异常也不会漏摘，不会跨命令残留。
/// </summary>
internal static class PowerMultiplayerScaling
{
    /// <summary>当前挂起中的 power 类型（用列表当栈，允许嵌套 / 同类型多份）。</summary>
    private static readonly List<Type> Suppressed = new();

    /// <summary>
    /// 在 <c>using</c> 块范围内，让 <typeparamref name="T"/> 这种 power 施加到敌人身上时**按传进去的层数**结算。
    /// </summary>
    public static IDisposable Suppress<T>() where T : PowerModel
    {
        Suppressed.Add(typeof(T));
        return new Scope(typeof(T));
    }

    /// <summary>这个 power（或其派生类）当前是否处于"按卡面值"窗口。</summary>
    internal static bool IsSuppressed(PowerModel power)
    {
        for (int i = 0; i < Suppressed.Count; i++)
        {
            if (Suppressed[i].IsInstanceOfType(power)) return true;
        }
        return false;
    }

    /// <summary>摘除单个挂起项（从后往前删，嵌套同类型也能正确配对）。</summary>
    private sealed class Scope : IDisposable
    {
        private readonly Type _type;

        public Scope(Type type) => _type = type;

        public void Dispose()
        {
            int i = Suppressed.LastIndexOf(_type);
            if (i >= 0) Suppressed.RemoveAt(i);
        }
    }
}

/// <summary>
/// 挂 <see cref="PowerModel.GetScaledAmountForMultiplayer"/> 的补丁本体 —— 细节与用法见
/// <see cref="PowerMultiplayerScaling"/> 的注释。
/// </summary>
[HarmonyPatch(typeof(PowerModel), nameof(PowerModel.GetScaledAmountForMultiplayer))]
internal static class PowerMultiplayerScalingPatch
{
    /// <summary>true = 走原逻辑（乘上去）；false = 我们接管（原样返回传进来的层数）。</summary>
    [HarmonyPrefix]
    private static bool Prefix(PowerModel __instance, decimal amount, ref decimal __result)
    {
        try
        {
            if (!PowerMultiplayerScaling.IsSuppressed(__instance)) return true;

            __result = amount;
            return false;
        }
        catch (Exception)
        {
            //补丁自己出错绝不能改数值：放行原逻辑（本工程纪律，见 MainFile 逐类兜异常的注释）。
            return true;
        }
    }
}
