using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 「神圣铠甲」：身上带 <see cref="PlatingPersistencePower"/> 时，覆甲不再在回合开始衰减。
///
/// 本体 <c>PlatingPower</c> 在 <c>AfterSideTurnStart</c> 里对自己 <c>PowerCmd.Decrement</c>
/// （敌人侧按玩家人数减），这里整段跳过。只拦带标记的玩家；敌人的覆甲照旧衰减。
///
/// ⚠️ 跳过 async 方法的前缀必须补 `__result = Task.CompletedTask`（项目纪律：
/// 返回 false 却留 null Task 会让调用方 await 崩，表现为回合开始卡死）。
/// </summary>
[HarmonyPatch(typeof(PlatingPower), nameof(PlatingPower.AfterSideTurnStart))]
internal static class PlatingPersistencePatch
{
    [HarmonyPrefix]
    private static bool Prefix(PlatingPower __instance, ref Task __result)
    {
        if (__instance.Owner.GetPower<PlatingPersistencePower>() == null) return true;

        __result = Task.CompletedTask;
        return false;
    }
}
