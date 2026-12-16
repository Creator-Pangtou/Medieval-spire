using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 防御性补丁：死尸跳过 AfterTurnStart。
///
/// 背景（历史问题，已通过"疫病改回合结束结算"根治）：疫病原在 BeforeSideTurnStart 结算，
/// StartTurn 的快照循环会对死尸调 AfterTurnStart → ClearBlock →
/// Hook.ShouldClearBlock(CombatState=null) → IterateCombatHookListeners(null) → NRE 卡死。
///
/// 现状（多人卡死排查，v0.4.4）：胧光怪幻象爪牙 / 玩家尸身等"保留在战斗列表的死尸"
/// 会进入 StartTurn 的 creaturesStartingTurn —— 对死尸调 AfterTurnStart。Harmony 对
/// async Task 方法的 prefix 返回 false（跳过）时 **`__result` 会保持 null**，
/// 这条链上任何人（别家模组挂在同一钩子上的 postfix、或调用方）拿到 null Task 都会炸。
/// 因此采用**双保险**：
///  prefix 能跳则跳，并且**在 prefix 里就把 `__result` 定成 Task.CompletedTask**；
///  postfix 再兜一道：只要 `__result` 还是 null（别的模组也跳了本方法时）就补一个已完成 Task。
/// </summary>
[HarmonyPatch(typeof(Creature), "AfterTurnStart", new[] { typeof(CombatSide) })]
internal static class SkipDeadCreatureAfterTurnStartPatch
{
    [HarmonyPrefix]
    private static bool SkipIfDead(Creature __instance, ref Task __result)
    {
        //活着就照常跑。
        if (!__instance.IsDead) return true;

        //已死生物（含刚在 BeforeSideTurnStart 中被杀、CombatState 已置 null 的死尸）：
        //不执行 AfterTurnStart，避免以 null CombatState 进入清格挡遍历 → NRE。
        //⚠️ **返回值必须在 prefix 里定好**：postfix 的执行顺序由各模组优先级决定，
        //   别人拿到 null Task 会直接 NRE（2026-10-11 的卡死事故就是这么来的，
        //   完整链条见 AfterBlockClearedSafeDispatchPatch 的类注释）。
        __result = Task.CompletedTask;
        return false;
    }

    /// <summary>
    /// 兜底：只要 `__result` 还是 null 就补一个已完成 Task —— 不限于死尸，别的模组跳过本方法时同样兜住。
    /// </summary>
    [HarmonyPostfix]
    private static void EnsureResult(ref Task __result)
    {
        if (__result is null) __result = Task.CompletedTask;
    }
}
