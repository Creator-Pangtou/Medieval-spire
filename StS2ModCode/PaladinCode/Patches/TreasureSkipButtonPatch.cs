using System;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 多人宝箱房：给堕落线圣骑士（牌组里有「傲慢」）补一个「跳过」按钮。
///
/// 本体只在单人把宝箱房的 Proceed 按钮切成 Skip；多人从来没有跳过入口，
/// 队友选完遗物后，带「傲慢」的玩家既投不了跳过票、也进不了下一层。
///
/// 这里复用宝箱房自己的 Proceed 按钮（与单人同款）：在
/// <c>NTreasureRoom.OpenChest</c> 初始化遗物展示时（InitializeRelics），
/// 若本机玩家牌组里有「傲慢」，把按钮文本/状态切成 Skip 并启用。
/// 点击后走本体 <c>OnProceedButtonReleased</c> 的 IsSkip 分支 → SkipRelicLocally()；
/// 所有玩家投票完成后 OpenChest 会照常把按钮恢复成 Proceed。
/// </summary>
[HarmonyPatch(typeof(NTreasureRoomRelicCollection), nameof(NTreasureRoomRelicCollection.InitializeRelics))]
internal static class TreasureSkipButtonPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureRoomRelicCollection __instance)
    {
        try
        {
            if (RunManager.Instance?.State is not { } runState) return;
            if (runState.Players.Count <= 1) return; // 单人本来就有跳过按钮

            // 空箱子（没有遗物可跳）不显示。
            if (RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics is not { Count: > 0 }) return;

            Player? me = LocalContext.GetMe(runState);
            if (me == null) return;
            if (PileType.Deck.GetPile(me)?.Cards.OfType<Squander>().Any() != true) return;

            NTreasureRoom? room = FindAncestor<NTreasureRoom>(__instance);
            if (room == null) return;

            // 同步内部状态，防止 ActiveScreenContext 更新时把按钮又禁用掉。
            // （私有嵌套枚举，publicizer 没开放，只能反射写。）
            SetProceedButtonState(room, "Skip");
            room.ProceedButton.UpdateText(NProceedButton.SkipLoc);
            room.ProceedButton.Enable();
            MainFile.Logger.Info($"[{MainFile.ModId}] 多人宝箱房：为「傲慢」添加跳过按钮");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] TreasureSkipButtonPatch failed: {e.Message}");
        }
    }

    private static T? FindAncestor<T>(Node node) where T : Node
    {
        Node? current = node.GetParent();
        while (current != null)
        {
            if (current is T match) return match;
            current = current.GetParent();
        }
        return null;
    }

    /// <summary>
    /// 反射写 NTreasureRoom 的私有 <c>_proceedButtonState</c>（ProceedButtonState 是私有嵌套枚举）。
    /// 0.111 没有这个字段，失败也无所谓；绝不能让它把后面的改文本/启用一起带走。
    /// </summary>
    private static void SetProceedButtonState(NTreasureRoom room, string name)
    {
        try
        {
            System.Reflection.FieldInfo? field = AccessTools.Field(typeof(NTreasureRoom), "_proceedButtonState");
            if (field == null) return;
            object? value = Enum.Parse(field.FieldType, name);
            field.SetValue(room, value);
        }
        catch (Exception)
        {
            // 旧版本没有该状态字段：跳过即可。
        }
    }
}
