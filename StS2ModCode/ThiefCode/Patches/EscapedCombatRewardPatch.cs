using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 黑雾逃走的战斗**不发奖励** —— 拦在本体自己那个判定点上。
///
/// ## 为什么打 <c>EncounterModel.ShouldGiveRewards</c>（getter）
/// 战斗结束时发不发奖励，本体只有一个判据（<c>NCombatRoom.OnCombatWon</c>）：
/// <code>
/// if (room.Encounter.ShouldGiveRewards) ShowRewards(room);
/// else                                 ProceedWithoutRewards();   // ← 等 1 秒直接推进，什么都不给
/// </code>
/// 把这里改成 false，走的正是本体**为"无奖励遭遇"准备的那条分支**（假人事件战等就用它）——
/// 不伪造战斗结果、不碰奖励生成、也不需要自己造"跳过界面"的流程 ✓。
///
/// ⚠️ 只补**基类**的 getter：几个"本来就不给奖励"的遭遇（如假人）自己 `override` 成 false，
/// 各自是独立方法、不走基类 —— 它们本来就不给奖励，不需要我们插手 ✓；
/// 而所有普通遭遇用的都是基类这一份 ✓。
///
/// ## 什么时候为 true
/// 见 <see cref="EscapedCombatSave"/>：药水丢出时置位（本场），进战斗房时按存档重算（读档后仍拦得住）。
/// </summary>
[HarmonyPatch(typeof(EncounterModel), "ShouldGiveRewards", MethodType.Getter)]
internal static class EscapedCombatRewardPatch
{
    [HarmonyPostfix]
    private static void SuppressRewardsAfterEscape(ref bool __result)
    {
        if (!__result) return;
        if (!EscapedCombatSave.CurrentCombatEscaped) return;

        __result = false;
    }
}

/// <summary>
/// 进战斗房时按存档重算"本场是否逃过"的开关。
///
/// ## 为什么必须是 <c>EnterInternal</c> 的 **prefix**
/// 重进一间"已结束"的战斗房（读档时最常见的形态）时，本体在 <c>CombatRoom.EnterInternal</c>
/// **前半段**就会 `StartPreFinishedCombat()` → `<c>if (Encounter.ShouldGiveRewards) OfferRoomEndRewards()</c>`
/// —— 也就是说奖励判定发生在 <c>Hook.AfterRoomEntered</c> **之前**。
/// 晚一步（postfix / 用 AfterRoomEntered 钩子）就拦不住那一发的奖励了，
/// 于是"逃完立刻存盘退出、再读档"能把奖励领回来 ✗。prefix 里改最稳。
///
/// 参数用**位置绑定**（<c>__0</c> = runState）：Harmony 按名字绑定，名字猜错是运行时才炸的错。
/// </summary>
[HarmonyPatch(typeof(CombatRoom), nameof(CombatRoom.EnterInternal))]
internal static class EscapedCombatRoomPatch
{
    [HarmonyPrefix]
    private static void RecomputeEscapeFlag(IRunState? __0)
    {
        EscapedCombatSave.RecomputeForRoom(__0);
    }
}
