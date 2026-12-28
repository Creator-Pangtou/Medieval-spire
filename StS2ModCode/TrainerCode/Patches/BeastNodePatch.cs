using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Monsters;
using TrainerMod.Systems;
using TrainerMod.UI;

namespace TrainerMod.Patches;

/// <summary>
/// 战斗房间就绪时装一个 <see cref="SlotBarKeeper"/>（每 0.5 秒补挂一次指令栏的保险丝）。
/// </summary>
[HarmonyPatch(typeof(NCombatRoom), "_Ready")]
internal static class CombatRoomReadyPatch
{
    private static void Postfix(NCombatRoom __instance)
    {
        SlotBarKeeper.EnsureInstalled(__instance);
    }
}

/// <summary>
/// 野兽节点就绪后建一次头顶指令栏（之后由摆位 / 交付 / 巡检负责重建）。
/// </summary>
[HarmonyPatch(typeof(NCreature), "_Ready")]
internal static class BeastNodePatch
{
    private static void Postfix(NCreature __instance)
    {
        try
        {
            if (__instance.Entity is not { } creature) return;
            if (creature.Monster is not BeastModel) return;

            if (BeastLayout.Remote(creature.PetOwner))
            {
                __instance.Hide();
                return;
            }
            CommandSlotBar.Refresh(creature);
        }
        catch (Exception)
        {
            // 补丁绝不能把战斗拖垮：出问题就只是没有头顶槽。
        }
    }
}

/// <summary>
/// 新生物进场后，把**该玩家场上的所有野兽**重新按固定锚点摆位。
///
/// ⚠️ 为什么不是只摆新来的那只：原版 <c>NCombatRoom.AddCreature</c> 在结尾会把
/// **这位玩家的所有宠物**重新横向排开（`list` 那段循环）。只摆新兽的话，
/// 先前的狼会被原版挪走 —— 这正是"唤醒熊之后狼的位置变了"的原因。
/// </summary>
[HarmonyPatch(typeof(NCombatRoom), "AddCreature")]
internal static class BeastAddedPatch
{
    private static void Postfix(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        try
        {
            var owner = creature?.PetOwner;
            if (owner != null)
            {
                foreach (var beast in BeastCommands.GetBeasts(owner))
                {
                    BeastLayout.ArrangeOne(beast);
                }
            }
            else
            {
                BeastLayout.ArrangeOne(creature);
            }
        }
        catch
        {
            // 摆位失败不该影响战斗。
        }
    }
}

[HarmonyPatch(typeof(NCombatRoom), "PositionPlayersAndPets")]
internal static class BeastLayoutPatch
{
    private static void Postfix(List<NCreature> creatureNodes)
    {
        BeastLayout.ArrangeAll(creatureNodes);
    }
}

/// <summary>野兽离场时注销挂件并清掉悬停提示（挂件节点会随 NCreature 一起销毁）。</summary>
[HarmonyPatch(typeof(NCombatRoom), "RemoveCreatureNode")]
internal static class BeastRemovedPatch
{
    private static void Postfix(NCreature node)
    {
        try
        {
            var creature = node?.Entity;
            if (creature == null) return;

            CommandSlotBar.Forget(creature);
            CommandSlotBar.ForgetPosition(creature);
            // 离场只清理该野兽，其他成员沿用开战时的位置。
        }
        catch
        {
            // 忽略。
        }
    }
}
