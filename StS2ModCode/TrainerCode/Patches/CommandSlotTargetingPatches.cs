using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Cards;
using TrainerMod.Systems;
using TrainerMod.UI;

namespace TrainerMod.Patches;

/// <summary>
/// 让**野兽头顶的指令栏**本身成为合法的拖拽目标。
///
/// 只放行生物本体是不够的：玩家瞄准的是兽头顶那个浮动的虚线框，它是一个 `Control`，
/// 引擎默认不会把任意节点当卡牌目标。原版模组用三件套解决，这里照搬：
///  1. <see cref="AllowedToTargetNodePatch"/> —— 允许把这个节点当目标；
///  2. <see cref="TargetHoverPollPatch"/> —— 拖放范围比可见槽大，
///     框外的有效区域需要主动调用 `OnNodeHovered`；
///  3. <see cref="SlotSelectionFinishedPatch"/> —— 松手时引擎拿到的是槽节点，
///     要换成**野兽的 `NCreature` 节点**（目标管理器最后要的是生物）。
/// </summary>
[HarmonyPatch(typeof(NTargetManager), "AllowedToTargetNode")]
internal static class AllowedToTargetNodePatch
{
    private static bool Prefix(Node node, ref bool __result)
    {
        var beast = CommandSlotBar.GetBeastForWidget(node);
        if (beast == null) return true;

        var card = CommandTargeting.DraggedCard;
        bool canTarget = TrainerCard.CanTargetBeasts(card);
        bool owned = card?.Owner != null && BeastCommands.IsOwnedBeast(beast, card.Owner);

        if (!canTarget || card?.Owner == null) return true;
        if (!owned) return true;

        __result = true;
        return false;
    }
}

/// <summary>每帧把"鼠标在哪个槽上"告诉 `NTargetManager`（见类注释第 2 条）。</summary>
[HarmonyPatch(typeof(NTargetManager), "_Process")]
internal static class TargetHoverPollPatch
{
    internal static readonly System.Func<NTargetManager, Node?> Current =
        AccessTools.PropertyGetter(typeof(NTargetManager), "HoveredNode").CreateDelegate<System.Func<NTargetManager, Node?>>();

    private static void Postfix(NTargetManager __instance)
    {
        CommandSlotBar.PollHover();
        BloodRiteBodyTarget.Update(__instance);
    }
}

/// <summary>松手时把"槽节点"换成"野兽节点"（见类注释第 3 条）。</summary>
[HarmonyPatch(typeof(NTargetManager), "SelectionFinished")]
internal static class SlotSelectionFinishedPatch
{
    private static void Postfix(ref Task<Node?> __result)
    {
        if (CommandSlotBar.HasWidgets && TrainerCard.CanTargetBeasts(CommandTargeting.DraggedCard)) __result = Remap(__result);
    }

    private static async Task<Node?> Remap(Task<Node?> original)
    {
        Node? node = await original;

        var beast = CommandSlotBar.GetBeastForWidget(node);
        var creatureNode = beast == null ? null : NCombatRoom.Instance?.GetCreatureNode(beast);


        if (beast == null) return node;
        return creatureNode ?? node;
    }
}

// Native targeting consumes HoveredNode immediately, before the next process tick.
[HarmonyPatch(typeof(NTargetManager), "_Input")]
internal static class CommandReleasePatch
{
    private static void Prefix(NTargetManager __instance, InputEvent __0)
    {
        if (__instance.IsInSelection && __0 is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } button)
            CommandSlotBar.PollHover(button.Position);
    }
}
