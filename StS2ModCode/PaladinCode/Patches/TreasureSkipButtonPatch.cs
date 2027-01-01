using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rewards;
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
/// 确认后走本体按钮的 IsSkip 分支 → SkipRelicLocally()；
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
            var sync = RunManager.Instance.TreasureRoomRelicSynchronizer;
            if (sync.CurrentRelics is not { Count: > 0 } || SquanderRelicChoices.Session(sync) != null) return;

            if (!HasArrogance(LocalContext.GetMe(runState))) return;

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

    internal static bool HasArrogance(Player? player) =>
        player?.Deck.Cards.OfType<Squander>().Any() == true;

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

// 只拦截本机宝箱按钮。确认后重新进入原版处理方法，保留单人出房和多人投票两条路径。
[HarmonyPatch]
internal static class TreasureSkipConfirmationPatch
{
    private static Node? _confirmed;

    // 0.111 同时有两个方法，Released 只负责打开地图。新版实际绑定的是 Released。
    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(NTreasureRoom), "OnProceedButtonPressed")
        ?? AccessTools.Method(typeof(NTreasureRoom), "OnProceedButtonReleased");

    // 三选一会在普通优先级的前置补丁中提交共享票，必须先弹出确认。
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static bool Prefix(NTreasureRoom __instance, MethodBase __originalMethod)
    {
        if (ReferenceEquals(_confirmed, __instance) || !__instance.ProceedButton.IsSkip) return true;
        var manager = RunManager.Instance;
        if (manager?.State is not { } run) return true;
        var me = LocalContext.GetMe(run);
        var sync = manager.TreasureRoomRelicSynchronizer;
        if (me == null || !TreasureSkipButtonPatch.HasArrogance(me) || sync.CurrentRelics is not { Count: > 0 }) return true;
        var session = SquanderRelicChoices.Session(sync);
        int? round = session == null ? null : SquanderRelicChoices.OfferRound(session);
        if (session != null && round == null) return true;
        if (sync.GetPlayerVote(me) is { voteReceived: true, index: null }) return false;

        TaskHelper.RunSafely(Confirm(__instance, __originalMethod, __instance.ProceedButton, () =>
            ReferenceEquals(RunManager.Instance?.TreasureRoomRelicSynchronizer, sync) &&
            ReferenceEquals(SquanderRelicChoices.Session(sync), session) &&
            (session == null || SquanderRelicChoices.OfferRound(session) == round), sync));
        return false;
    }

    internal static bool Personal(NRewardsScreen screen, MethodBase original, NProceedButton button, RewardsSet set)
    {
        if (ReferenceEquals(_confirmed, screen) || !button.IsSkip ||
            SquanderRelicChoices.ChestChoice(set) is not { } choice || !SquanderRelicChoices.CanSkip(choice) ||
            !TreasureSkipButtonPatch.HasArrogance(set.Player) || !LocalContext.IsMe(set.Player)) return true;
        TaskHelper.RunSafely(Confirm(screen, original, button, () =>
            ReferenceEquals(NOverlayStack.Instance?.Peek(), screen) &&
            ReferenceEquals(SquanderRelicChoices.ChestChoice(set), choice) && SquanderRelicChoices.CanSkip(choice) &&
            RunManager.Instance?.RewardsSetSynchronizer.IsRewardsSetCompleted(set) == false));
        return false;
    }

    private static async Task Confirm(Node source, MethodBase original, NProceedButton button,
        Func<bool> stillCurrent, TreasureRoomRelicSynchronizer? sync = null)
    {
        if (NModalContainer.Instance is not { } container || container.OpenModal != null) return;
        var popup = NGenericPopup.Create();
        if (popup == null) return;
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Cancel() => cancelled.TrySetResult();
        source.TreeExiting += Cancel;
        popup.TreeExiting += Cancel;
        try
        {
            container.Add(popup);
            var body = new LocString("vow_ui", "SQUANDER_SKIP.description");
            body.Add("FromCard", new LocString("cards", "STS2MOD-SQUANDER.title").GetFormattedText());
            body.Add("ToCard", new LocString("cards", "STS2MOD-ABANDON_HOLY_LIGHT.title").GetFormattedText());
            // 与原版放弃对局弹窗一致，由 NVerticalPopup 绑定原生取消、确认按钮及快捷键。
            var answer = popup.WaitForConfirmation(body, new LocString("vow_ui", "SQUANDER_SKIP.title"),
                new LocString("main_menu_ui", "GENERIC_POPUP.cancel"),
                new LocString("main_menu_ui", "GENERIC_POPUP.confirm"));
            if (sync == null)
            {
                if (!await Accepted(answer, cancelled.Task)) return;
            }
            else if (!await ConfirmedForCurrentOffer(sync, answer, cancelled.Task)) return;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(source)) source.TreeExiting -= Cancel;
            if (GodotObject.IsInstanceValid(popup)) popup.TreeExiting -= Cancel;
            if (GodotObject.IsInstanceValid(container) && ReferenceEquals(container.OpenModal, popup))
                container.Clear();
        }

        // 旧弹窗不能误点已恢复为「继续」的按钮。
        if (!GodotObject.IsInstanceValid(source) || !source.IsInsideTree() || source.IsQueuedForDeletion()
            || !GodotObject.IsInstanceValid(button) || !button.IsSkip || !stillCurrent()) return;

        _confirmed = source;
        try { original.Invoke(source, [button]); }
        finally { _confirmed = null; }
    }

    private static async Task<bool> Accepted(Task<bool> answer, Task cancelled) =>
        await Task.WhenAny(answer, cancelled) == answer && !cancelled.IsCompleted && await answer;

    // 改票期间队友可能已完成分配。原版多轮宝箱会在同一个列表中移除已发放的遗物。
    private static async Task<bool> ConfirmedForCurrentOffer(TreasureRoomRelicSynchronizer sync,
        Task<bool> answer, Task cancelled)
    {
        if (sync.CurrentRelics is not { Count: > 0 } relics) return false;
        int count = relics.Count;
        if (!await Accepted(answer, cancelled)) return false;
        return ReferenceEquals(sync.CurrentRelics, relics) && relics.Count == count;
    }
}

[HarmonyPatch(typeof(NRewardsScreen), "OnProceedButtonPressed")]
internal static class SquanderPersonalSkipConfirmationPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NRewardsScreen __instance, MethodBase __originalMethod, bool ____isTerminal,
        NProceedButton ____proceedButton, RewardsSet ____rewardsSet) =>
        ____isTerminal || TreasureSkipConfirmationPatch.Personal(__instance, __originalMethod, ____proceedButton, ____rewardsSet);
}
