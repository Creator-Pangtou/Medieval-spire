using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.PaladinCode.Visuals;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 圣骑士「黑化任务线」战斗立绘换色 —— 见 <see cref="PaladinDarkVisuals"/>。
///
/// 挂在 <see cref="NCreature"/> 自己的 `_Ready` 上：`NCreature.Create` 在放进场景树之前
/// 就把 `Entity` / `Visuals` 赋好了（本体源码），所以 `_Ready` 时 `%Visuals` 一定在。
/// 角色节点每场战斗重建，而誓言牌只在战斗结束后变化 → "下一场战斗生效"足够，
/// 不需要逐帧轮询、不需要额外的牌变化钩子。
///
/// ⚠️ 注解的目标类型是**声明 `_Ready` 的类**（`NCreature` 自己）——写到继承者上
/// 能编译但运行解析不到，`PatchAll` 会整体中断（本工程的 Harmony 老坑）。
/// </summary>
[HarmonyPatch(typeof(NCreature), "_Ready")]
internal static class PaladinDarkVisualsPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCreature __instance)
    {
        try
        {
            PaladinDarkVisuals.Sync(__instance);
        }
        catch (Exception e)
        {
            // UI/视觉路径：异常绝不能打断 NCreature 的初始化。
            StS2Mod.StS2ModCode.MainFile.Logger.Warn(
                $"[{StS2Mod.StS2ModCode.MainFile.ModId}] PaladinDarkVisualsPatch failed: {e.Message}");
        }
    }
}
