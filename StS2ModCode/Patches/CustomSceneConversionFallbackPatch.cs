using System;
using BaseLib.Utils.NodeFactories;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 防御补丁：自定义"贴图版"角色场景（商店 / 休息处 / 能量计数器）在 BaseLib 自动转换没生效时兜底。
///
/// 背景（2026-12-03 玩家日志：**商店 / 休息处黑屏**）：
/// 我们把 merchant_*.tscn / rest_site_*.tscn / energy_counter_*.tscn 做成了**裸 Node2D/Sprite2D + 贴图**，
/// 根节点没有（也不可能有）游戏本体的 C# 脚本，所以原版这三处都是
/// <c>PreloadManager.Cache.GetScene(path).Instantiate&lt;NMerchantCharacter/&gt;()</c> 直接强转，
/// 依赖 BaseLib 在 <c>PackedScene.Instantiate</c> 上的 postfix 把裸节点换成正确类型。
///
/// 实测这个转换**并不可靠**：同版本、同模组包，一份日志里转换成功（之后又踩 BaseLib 的
/// `CreatedFromFactory` 标记漏洞、原版 _Ready 仍抛 Spine 异常，见 Animation/GameOverDeathAnimPatch.cs），
/// 另一份日志里**完全没有转换**（没有任何 Auto-converted 行）→ 原版 `Instantiate&lt;T&gt;` 的 cast
/// 直接抛 <see cref="InvalidCastException"/>&gt;：
///  · 商店：`NMerchantRoom.AfterRoomIsLoaded` 在循环里抛 → 房间 _Ready 中断 →
///    随后 `OnActiveScreenUpdated` NRE、`MoveToMapCoordAction` 失败 → 黑屏；
///  · 休息处：`NRestSiteCharacter.Create` 抛 → 休息处房间初始化失败 → 黑屏；
///  · 能量计数器：`NEnergyCounter.Create` 抛 → 战斗 UI 初始化失败。
///
/// 修法：给这三个"唯一入口"挂 Harmony **finalizer**——只在原版抛 InvalidCastException 时接管，
/// 用 BaseLib 的 NodeFactory 显式做一次转换（这条路径不依赖 Instantiate 的 postfix，且会把节点标记成
/// factory-created，顺带绕开 BaseLib 的 _Ready 标记漏洞），然后照原版语义补齐字段。
/// 其它异常原样放行；兜底自身失败也返回原异常，不掩盖问题。
/// </summary>
internal static class CustomSceneConversionFallback
{
    /// <summary>
    /// 显式把"裸场景"转成目标节点类型。走 BaseLib 工厂，不依赖 Instantiate 的自动转换 postfix。
    /// </summary>
    internal static T CreateVisual<T>(string scenePath) where T : Node, new()
    {
        return NodeFactory<T>.CreateFromScene(PreloadManager.Cache.GetScene(scenePath));
    }
}

/// <summary>
/// 商店：原版在 `AfterRoomIsLoaded` 里逐个玩家 `Instantiate&lt;NMerchantCharacter&gt;`；
/// 任一玩家（通常是本地玩家）的场景没被自动转换就会抛 InvalidCastException，房间初始化中断 → 黑屏。
/// 这里接管异常，按原版网格布局重建全部玩家形象。
/// </summary>
[HarmonyPatch(typeof(NMerchantRoom), "AfterRoomIsLoaded")]
internal static class MerchantRoomVisualFallbackPatch
{
    [HarmonyFinalizer]
    private static Exception? RecoverFromInvalidCast(NMerchantRoom __instance, Exception? __exception)
    {
        if (__exception is not InvalidCastException) return __exception;

        try
        {
            RebuildPlayerVisuals(__instance);
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 商店：玩家形象场景未经 BaseLib 自动转换（裸节点强转失败），已用工厂兜底重建，房间继续加载。");
            return null; // 吞掉异常，让房间 _Ready 正常收尾。
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 商店：玩家形象兜底重建失败，保留原异常：{e}");
            return __exception;
        }
    }

    private static void RebuildPlayerVisuals(NMerchantRoom room)
    {
        Control container = room.GetNode<Control>("%CharacterContainer");

        // 原版可能在转换失败前已经加过一部分形象：清掉重来。
        foreach (NMerchantCharacter visual in room._playerVisuals)
        {
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        }
        room._playerVisuals.Clear();

        // 与 0.113/0.114 原版布局同口径：ceil(sqrt(n)) 列，行首 -140*i，逐列右移 275，纵向 -50*i。
        int columns = Mathf.CeilToInt(Mathf.Sqrt(room._players.Count));
        int index = 0;
        for (int i = 0; i < columns; i++)
        {
            float x = -140f * i;
            for (int j = 0; j < columns; j++)
            {
                if (index >= room._players.Count) break;

                Player player = room._players[index];
                NMerchantCharacter visual;
                try
                {
                    visual = CustomSceneConversionFallback.CreateVisual<NMerchantCharacter>(
                        player.Character.MerchantAnimPath);
                }
                catch (Exception e)
                {
                    MainFile.Logger.Warn(
                        $"[{MainFile.ModId}] 商店：玩家 {player.NetId} 的商人形象（{player.Character.MerchantAnimPath}）仍无法创建，跳过：{e.Message}");
                    index++;
                    continue;
                }

                container.AddChildSafely(visual);
                container.MoveChildSafely(visual, 0);
                visual.Position = new Vector2(x, -50f * i);
                if (i > 0)
                {
                    visual.Modulate = new Color(0.5f, 0.5f, 0.5f);
                }

                x -= 275f;
                room._playerVisuals.Add(visual);
                index++;
            }
        }
    }
}

/// <summary>
/// 休息处：原版 `NRestSiteCharacter.Create` 对 `RestSiteAnimPath` 做同样的强转；
/// 失败时休息处房间初始化中断 → 黑屏。这里用工厂显式转换并补齐 Player / _characterIndex。
/// </summary>
[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.Create))]
internal static class RestSiteCharacterCreateFallbackPatch
{
    [HarmonyFinalizer]
    private static Exception? RecoverFromInvalidCast(
        Player player,
        int characterIndex,
        ref NRestSiteCharacter __result,
        Exception? __exception)
    {
        if (__exception is not InvalidCastException) return __exception;

        try
        {
            NRestSiteCharacter character = CustomSceneConversionFallback.CreateVisual<NRestSiteCharacter>(
                player.Character.RestSiteAnimPath);
            character.Player = player;
            character._characterIndex = characterIndex;
            __result = character;

            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 休息处：角色场景未经 BaseLib 自动转换（裸节点强转失败），已用工厂兜底创建。");
            return null;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 休息处：角色形象兜底创建失败，保留原异常：{e}");
            return __exception;
        }
    }
}

/// <summary>
/// 能量计数器：`NEnergyCounter.Create` 同样是裸场景强转。失败会让战斗 UI 初始化中断
/// （日志里暂时没有这类报告，但根因与商店/休息处完全一样，这里一起兜住）。
/// </summary>
[HarmonyPatch(typeof(NEnergyCounter), nameof(NEnergyCounter.Create))]
internal static class EnergyCounterCreateFallbackPatch
{
    [HarmonyFinalizer]
    private static Exception? RecoverFromInvalidCast(
        Player player,
        ref NEnergyCounter? __result,
        Exception? __exception)
    {
        if (__exception is not InvalidCastException) return __exception;

        try
        {
            NEnergyCounter counter = CustomSceneConversionFallback.CreateVisual<NEnergyCounter>(
                player.Character.EnergyCounterPath);
            counter._player = player;
            __result = counter;

            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 能量计数器：场景未经 BaseLib 自动转换（裸节点强转失败），已用工厂兜底创建。");
            return null;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 能量计数器：兜底创建失败，保留原异常：{e}");
            return __exception;
        }
    }
}
