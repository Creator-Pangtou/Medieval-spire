using System;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using TrainerMod.Content.Cards;
using TrainerMod.UI;

namespace TrainerMod.Patches;

// 多目标牌仍按原生流程判断出牌区、取消和松手。只借用箭头，不启动强制选目标。
[HarmonyPatch(typeof(NMouseCardPlay), "MultiCreatureTargeting")]
internal static class CommandDragArrow
{
    private static readonly Action<NCardPlay> CenterCard =
        AccessTools.Method(typeof(NCardPlay), "CenterCard").CreateDelegate<Action<NCardPlay>>();
    private static NMouseCardPlay? active;
    private static NTargetingArrow? arrow;
    private static bool highlighted;

    private static void Prefix(NMouseCardPlay __instance, TargetMode __0)
    {
        if (__instance.Holder?.CardModel is { } card && TrainerCommandCard.UsesSlotDrop(card))
            CommandTargeting.Begin(__instance, __0);
    }

    private static void Postfix(NMouseCardPlay __instance, ref Task __result)
    {
        if (__result.IsCompleted || active != null) return;
        var card = __instance.Holder?.CardModel;
        if (card is not TrainerCommandCard command || !TrainerCommandCard.UsesSlotDrop(command)
            || CommandSlotBar.GetSlotGlobalPosition(command.Owner) == null) return;
        var manager = NTargetManager.Instance;
        if (manager == null || manager.IsInSelection) return;
        var native = manager.GetNodeOrNull<NTargetingArrow>("TargetingArrow");
        if (native == null || native.Visible || __instance.Holder?.CardNode is not { } node) return;

        active = __instance;
        arrow = native;
        __result = DrawUntilFinished(__instance, node, native, __result);
    }

    private static async Task DrawUntilFinished(NMouseCardPlay play, Control cardNode, NTargetingArrow native, Task targeting)
    {
        try
        {
            native.StartDrawingFrom(cardNode, false);
            Update(play);
            await targeting;
        }
        finally
        {
            active = null;
            arrow = null;
            highlighted = false;
            CommandSlotBar.HighlightDrop(null);
            if (GodotObject.IsInstanceValid(native) && native.IsInsideTree() &&
                NTargetManager.Instance is { IsInSelection: false }) native.StopDrawing();
        }
    }

    internal static void Update(NMouseCardPlay play)
    {
        if (active != play || arrow == null || !GodotObject.IsInstanceValid(arrow)
            || NTargetManager.Instance is not { IsInSelection: false }) return;
        if (play.Holder?.CardModel is not { } card) return;
        CenterCard(play);
        var selected = CommandTargeting.DropTarget(card);
        CommandSlotBar.HighlightDrop(selected);
        bool overSlot = selected != null;
        if (overSlot == highlighted) return;
        highlighted = overSlot;
        if (overSlot) arrow.SetHighlightingOn(false);
        else arrow.SetHighlightingOff();
    }

    internal static void Snap(NTargetingArrow instance, ref Vector2 position)
    {
        if (active != null && instance == arrow && NTargetManager.Instance is { IsInSelection: false })
            position = CommandSlotBar.SnapArrow(CommandTargeting.Preview(active), position);
    }
}

[HarmonyPatch(typeof(NTargetingArrow), nameof(NTargetingArrow.UpdateDrawingTo))]
internal static class CommandSnapArrow
{
    private static void Prefix(NTargetingArrow __instance, ref Vector2 __0) =>
        CommandDragArrow.Snap(__instance, ref __0);
}

[HarmonyPatch(typeof(NMouseCardPlay), "_Input")]
internal static class CommandDropInput
{
    private static void Prefix(NMouseCardPlay __instance, InputEvent __0)
    {
        if (__0 is InputEventMouseMotion or InputEventMouseButton { ButtonIndex: MouseButton.Left })
            CommandTargeting.Record(__instance, (InputEventMouse)__0);
    }
}

// LerpToMouse 每帧设置跟随鼠标的位置，在同一帧改回瞄准位置，避免卡面挡住指令栏。
[HarmonyPatch(typeof(NMouseCardPlay), "LerpToMouse")]
internal static class CommandDragPosition
{
    private static void Postfix(NMouseCardPlay __instance) => CommandDragArrow.Update(__instance);
}
