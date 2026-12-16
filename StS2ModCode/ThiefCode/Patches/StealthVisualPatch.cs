using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.ThiefCode.UI;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 让「隐匿」改变角色外观（半透明）—— 见 <see cref="StealthTranslucency"/>。
///
/// ## 补三个点，都是 `NCreature` 自己的回调，**不轮询**
///  · `OnPowerApplied(PowerModel)` —— 状态挂上时；
///  · `OnPowerRemoved(PowerModel)` —— 状态没了时（`PowerCmd.Remove`、层数归零的自动移除都走这里）；
///  · `_Ready()` —— 兜底：**节点重建时隐匿已经挂着**（读档 / 战斗中途重建生物节点）的那一次，
///    那两个事件不会补发，只在 `_Ready` 里问一次。
///
/// ⚠️ 两个方法都是 **private** 的，所以只能用字符串名定位（跨类写 `nameof` 会因可见性编译不过）。
/// 注解的目标类型必须是**声明该方法的类**（就是 <see cref="NCreature"/> 自己）——
/// 这是本工程的 Harmony 老坑：写到继承者上能编译、运行却解析不到，
/// 而 `PatchAll` 会因这一个失败**整体中断**（本树已改成逐类 try/catch，坏掉的只会有这一个补丁类）。
///
/// ⚠️ 三个回调都只是在"状态可能变了"时被叫到，<see cref="StealthTranslucency.Sync"/> 自己幂等，
/// 所以不需要额外判重。
/// </summary>
[HarmonyPatch]
internal static class StealthVisualPatch
{
    /// <summary>生物节点就绪：此时 `Entity` / `Visuals` 都已备好（同「预谋槽」挂载补丁的时机）。</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCreature), "_Ready")]
    private static void ReadyPostfix(NCreature __instance)
    {
        StealthTranslucency.Sync(__instance);
    }

    /// <summary>有状态挂到这个生物头上：是隐匿就变淡。</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCreature), "OnPowerApplied")]
    private static void PowerAppliedPostfix(NCreature __instance)
    {
        StealthTranslucency.Sync(__instance);
    }

    /// <summary>有状态从这个生物头上移除：是隐匿就还原（整叠移除、层数归零都是这条路）。</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCreature), "OnPowerRemoved")]
    private static void PowerRemovedPostfix(NCreature __instance)
    {
        StealthTranslucency.Sync(__instance);
    }
}
