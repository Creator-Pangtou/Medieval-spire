using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 防御补丁：回合开始广播（BeforeSideTurnStart / AfterSideTurnStart）过滤死尸参与者。
///
/// 背景（联机卡死排查，两次 NRE 的共同窗口）：
///  - 胧光怪的幻象爪牙（Parafright）死亡后**留在 Enemies 列表等待复活**
///    （IllusionPower 的 REVIVE_MOVE 机制：ShouldCreatureBeRemovedFromCombatAfterDeath
///    返回 false，死后带 MinionPower+IllusionPower 留在战斗）。
///  - 玩家死亡后尸身也保留在场上（玩家 stick around）。
///  - StartTurn 把这些死尸放进 creaturesStartingTurn 传给 Hook.BeforeSideTurnStart /
///    AfterSideTurnStart —— 联机实战中该路径抛 NullReferenceException 卡死
///    （堆栈只有 CombatManager.StartTurn，无模组帧；async 恢复段异常 Harmony finalizer
///    捕获不到，日志无模组错误）。
///
/// 死尸本就不该参与回合开始广播：它们的相关 hook 均为基类 no-op（原版死尸在
/// participants 里也不产生任何效果），过滤后行为与原版设计一致，同时消除死尸
/// 进入回合开始流程的一切路径。
///
/// 实现说明：beta 冒烟发现 class 级叠两个 [HarmonyPatch] + 单一 prefix 时只挂上了一个
/// 目标（日志 12/13）；0.108 起 Hook 方法带 participants 参数，配对语义不确定。
/// 现改为 OrobasUpgradePatch 同款范式——class 级空 [HarmonyPatch]，每个 prefix 方法
/// 自带目标属性，保证两个 hook 都确定性挂载。
/// </summary>
[HarmonyPatch]
internal static class FilterDeadSideTurnStartParticipantsPatch
{
    [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnStart))]
    [HarmonyPrefix]
    private static void FilterDeadBeforeSideTurnStart(ref IReadOnlyList<Creature> participants)
    {
        FilterDeadParticipants(ref participants);
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterSideTurnStart))]
    [HarmonyPrefix]
    private static void FilterDeadAfterSideTurnStart(ref IReadOnlyList<Creature> participants)
    {
        FilterDeadParticipants(ref participants);
    }

    private static void FilterDeadParticipants(ref IReadOnlyList<Creature> participants)
    {
        if (participants.Any(c => c.IsDead))
        {
            List<Creature> alive = participants.Where(c => !c.IsDead).ToList();
            GD.PushWarning($"[StS2Mod] SideTurnStart 参与者过滤死尸 {participants.Count - alive.Count} 个");
            participants = alive;
        }
    }
}
