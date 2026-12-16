using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 防御性补丁：死尸跳过 Creature.BeforeTurnStart。
///
/// 与 SkipDeadCreatureAfterTurnStartPatch 同模式：回合开始流程（StartTurn）的快照循环
/// creaturesStartingTurn 会包含死尸（玩家死亡后尸身保留在场上），死尸本就不该执行
/// 回合开始逻辑。BeforeTurnStart 内部遍历 powers 记录 AmountOnTurnStart（死尸 powers
/// 已被移除，正常为空），防御性跳过，成本为零，杜绝任何死尸进入回合开始流程的路径。
/// </summary>
[HarmonyPatch(typeof(Creature), "BeforeTurnStart", new[] { typeof(CombatSide) })]
internal static class SkipDeadCreatureBeforeTurnStartPatch
{
    [HarmonyPrefix]
    private static bool SkipIfDead(Creature __instance)
    {
        return !__instance.IsDead;
    }
}
