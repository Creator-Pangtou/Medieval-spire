using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.sts2.Core.Nodes.TopBar;
using StS2Mod.PaladinCode.Visuals;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 黑化线的**头像**换色 —— 与战斗立绘同一套 shader（<see cref="PaladinDarkVisuals"/>）。
///
/// 覆盖三处会长期显示的头像：
///  · `NTopBarPortrait`（顶栏玩家肖像，整局常驻）—— Initialize 后给里面的 TextureRect 上色；
///  · `NMapMarker`（地图上的玩家标记）—— 本身是 TextureRect，Initialize 后上色；
///  · `NMultiplayerPlayerState`（多人战斗里的玩家面板头像）—— `_Ready` 里取 `%CharacterIcon`。
///
/// ⚠️ 这几个节点**不会随战斗重建**，而誓言牌是在战斗结束时变化的 →
/// 初始化那一次之外还要订阅牌组变化（<see cref="PaladinDarkVisuals.WatchDeck"/>），
/// 否则整局停在原色。战斗立绘不需要：`NCreature` 每场战斗重建。
/// </summary>
[HarmonyPatch]
internal static class PaladinDarkPortraitPatch
{
    /// <summary>
    /// 顶栏初始化（`NGlobalUi.Initialize` 里调）——从**外层**拿 `%TopBarPortrait` 再递归上色。
    /// 比只挂 `NTopBarPortrait.Initialize` 更稳：即使那个方法被别的补丁跳过/内联，
    /// 这里也一定能跑到（顶栏的 HP/金币等都靠它初始化）。
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NTopBar), nameof(NTopBar.Initialize))]
    private static void TopBarPostfix(NTopBar __instance, IRunState runState)
    {
        try
        {
            if (LocalContext.GetMe(runState) is not { } player) return;
            if (__instance.GetNodeOrNull<Control>("%TopBarPortrait") is not { } portrait) return;

            void Refresh() => PaladinDarkVisuals.SyncPortrait(portrait, player);
            Refresh();
            Callable.From(Refresh).CallDeferred();
            PaladinDarkVisuals.WatchDeck(portrait, player, Refresh);

            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 顶栏换色(bar): dark={PaladinDarkVisuals.IsDarkPaladin(player)}, " +
                $"portraitChildren={portrait.GetChildCount()}");
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NTopBarPortrait), nameof(NTopBarPortrait.Initialize))]
    private static void TopBarPortraitPostfix(NTopBarPortrait __instance, Player player)
    {
        try
        {
            void Refresh() => PaladinDarkVisuals.SyncPortrait(__instance, player);

            // `Initialize` 里的 AddChildSafely 在"节点在树内但尚未 ready"时会**延迟到下一帧**，
            // 所以这里立刻刷一次之外还要延后一帧再刷（幂等），否则读档时图标子节点还没挂上。
            Refresh();
            Callable.From(Refresh).CallDeferred();
            __instance.TreeEntered += Refresh;

            // 临时诊断（验证完可删）：看这条就知道是"判定没命中"还是"节点没找到"。
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 顶栏肖像换色: dark={PaladinDarkVisuals.IsDarkPaladin(player)}, " +
                $"children={__instance.GetChildCount()}, player={player.NetId}");

            PaladinDarkVisuals.WatchDeck(__instance, player, Refresh);
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NMapMarker), nameof(NMapMarker.Initialize))]
    private static void MapMarkerPostfix(NMapMarker __instance, Player player)
    {
        try
        {
            void Refresh() =>
                PaladinDarkVisuals.SyncCanvasItem(__instance, PaladinDarkVisuals.IsDarkPaladin(player));
            Refresh();
            PaladinDarkVisuals.WatchDeck(__instance, player, Refresh);
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    /// <summary>
    /// 多人玩家面板：`_Ready` 是 private override，只能用字符串名定位
    /// （目标类型必须是**声明它**的 `NMultiplayerPlayerState`）。
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NMultiplayerPlayerState), "_Ready")]
    private static void MultiplayerStatePostfix(NMultiplayerPlayerState __instance)
    {
        try
        {
            if (__instance.Player is not { } player) return;
            if (__instance.GetNodeOrNull<TextureRect>("%CharacterIcon") is not { } icon) return;

            void Refresh() =>
                PaladinDarkVisuals.SyncCanvasItem(icon, PaladinDarkVisuals.IsDarkPaladin(player));
            Refresh();
            PaladinDarkVisuals.WatchDeck(__instance, player, Refresh);
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    private static void Warn(Exception e) =>
        MainFile.Logger.Warn($"[{MainFile.ModId}] PaladinDarkPortraitPatch failed: {e.Message}");
}
