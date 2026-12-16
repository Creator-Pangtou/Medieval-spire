using System;
using System.Reflection;
using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// BaseLib 场景转换登记的**缺模型兜底**（角色开关 × BaseLib 的兼容层）。
///
/// 背景：BaseLib 的 <c>PostModInitPatch.RegisterSceneConversions</c>（挂在 <c>ModelDb.Preload</c>
/// 的 postfix）会遍历 <c>ReflectionHelper.ModTypes</c>，把每个实现 <c>ISceneConversions</c> 的模型
/// 从 ModelDb 里取出来、调用它自己的场景登记：
///
///   <c>(ModelDb.GetById&lt;AbstractModel&gt;(ModelDb.GetId(type)) as ISceneConversions)?.RegisterSceneConversions()</c>
///
/// 角色开关（<see cref="CharacterContentFilter"/>）在 ModelDb 建库时就把被关闭角色的模型类型
/// 整体过滤掉了——于是这段循环摸到 `CHARACTER.STS2MOD-THIEF` 之类的 id 会抛
/// <c>ModelNotFoundException</c>，而且**没有任何地方接住它**：
/// 整个 <c>OneTimeInitialization.ExecuteDeferred()</c> 任务就此中断——排在后面的所有类型
/// （包括其他模组的自定义角色）都不再登记场景，<c>PrewarmJit()</c> 等后续步骤也被跳过。
/// 2026-12-12 玩家日志实测（v5.5.3 + 四个角色关闭）：
///   `[ERROR] ModelNotFoundException: Model id=CHARACTER.STS2MOD-THIEF not found`
///   + 启动后迟到的 unobserved AggregateException。
///
/// 修法：在原方法前接管（仅当本模组有角色被关闭时）。循环逻辑照抄 BaseLib 3.4.9，
/// 只把**每个类型单独 try/catch**：模型不在 ModelDb 里的（只可能是被开关关掉的角色）跳过并
/// 记一行日志，其余类型照常登记。五个角色全开时完全放行原方法（行为与不装本补丁一致）。
///
/// ⚠️ BaseLib 若在未来版本改写这段循环（新增要登记的场景类型等），本补丁的副本会落后——
/// 只影响「有角色被关闭」这一种配置；届时按新实现同步即可。
/// </summary>
[HarmonyPatch]
internal static class BaseLibSceneConversionGuardPatch
{
    private static bool _logged;

    private static MethodBase? TargetMethod()
    {
        Type? type = AccessTools.TypeByName("BaseLib.Patches.PostModInitPatch+RegisterSceneConversions");
        return type == null ? null : AccessTools.Method(type, "EnsureScenePathsRegistered");
    }

    //找不到目标（BaseLib 改名/重写）就静默跳过——不能连坐本模组其它补丁的挂载。
    private static bool Prepare() => TargetMethod() != null;

    [HarmonyPrefix]
    private static bool Prefix()
    {
        //全开：完全走 BaseLib 原逻辑。
        if (!CharacterToggles.AnyDisabled) return true;

        int skipped = 0;
        foreach (Type type in ReflectionHelper.ModTypes)
        {
            if (type == null || type.IsAbstract || type.IsInterface) continue;
            if (!type.IsAssignableTo(typeof(AbstractModel))) continue;
            if (!type.IsAssignableTo(typeof(ISceneConversions))) continue;

            try
            {
                if (ModelDb.GetById<AbstractModel>(ModelDb.GetId(type)) is ISceneConversions conversions)
                {
                    conversions.RegisterSceneConversions();
                }
            }
            catch (Exception e)
            {
                //被角色开关过滤掉的模型不在 ModelDb 里——跳过，不中断其余类型。
                skipped++;
                if (skipped <= 5)
                {
                    MainFile.Logger.Warn(
                        $"[{MainFile.ModId}] 场景转换登记跳过 {type.Name}: {e.GetType().Name}: {e.Message}");
                }
            }
        }

        if (skipped > 0 && !_logged)
        {
            _logged = true;
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 场景转换登记：{skipped} 个类型因模型被角色开关过滤而跳过（其余照常登记）");
        }

        return false; //已替代 BaseLib 原方法
    }
}
