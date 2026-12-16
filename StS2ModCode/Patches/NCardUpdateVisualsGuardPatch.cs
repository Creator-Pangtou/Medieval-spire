using System;
using System.Threading;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 第三方卡面模组在 `NCard.UpdateVisuals` 里抛异常时的**保命兜底**（只兜视觉）。
///
/// ## 症状与真凶（2026-12-05 玩家日志：圣骑士一进战斗就卡死、卡面停在屏幕左上角）
///
/// 日志里 4 次圣骑士战斗的 `turn loop died` 全是同一条栈：
/// <code>
/// ObjectDisposedException: Cannot access a disposed object.
/// Object name: 'Godot.CompressedTexture2D'.
///   at cae_4d94eddc2677.PortraitPatch.RestoreDefaultState(String cardId, TextureRect rect, ...)
///   at cae_4d94eddc2677.PortraitPatch.UpdateVisualsPostfix(NCard __instance, ...)
///   at MegaCrit.Sts2.Core.Nodes.Cards.NCard.UpdateVisuals
///   at CardPileCmd.CreateCardNodeAndUpdateVisuals(...)
///   at CardPileCmd.GetTweenForCardsChangingPiles(...)
///   at CardPileCmd.DrawInternal(...) → CombatManager.SetupPlayerTurn(...)
/// </code>
/// `cae_4d94eddc2677` 是工坊 **3819593207**「No color cards lewd full feminization complete
/// version」的程序集（日志加载该 DLL 后立刻以这个名字调 MainFile）。它对我们自定义的
/// 圣骑士卡（`StS2Mod.PaladinCode.Cards.StrikePaladin` 等）报 "font entry not matched"，
/// 随后 `RestoreDefaultState` 拿着**已释放的** `CompressedTexture2D` 去 `SetTexture`。
///
/// ## 为什么表现是"卡在左上角 + 卡死"
///
/// `CardPileCmd.CreateCardNodeAndUpdateVisuals` 的顺序是：先把新 NCard `AddChild` 到
/// `NCombatRoom.Instance.Ui`（UI 根节点，原点 = 屏幕左上角），**之后**才 `UpdateVisuals`
/// 并设置坐标。异常一抛，坐标那几行永远不执行 → 节点停在 (0,0)，就是玩家看到的左上角；
/// 异常继续穿透 `DrawInternal` / `SetupPlayerTurn` → turn loop died，整场战斗卡死。
/// 只有圣骑士触发，是因为那个模组只对圣骑士卡走了这条坏掉的默认恢复路径，其他角色正常。
///
/// ## 兜底做什么
///
/// 只吞 `ObjectDisposedException`：让 `CreateCardNodeAndUpdateVisuals` 继续走完定位/入堆，
/// 战斗不再被一张画不出来的卡面拖死（卡面可能缺图/花掉，但游戏能继续）。
/// 其它异常（包括本模组自己抛的）**原样放行**，不掩盖问题。
/// `UpdateVisuals` 只改显示状态，不影响结算与联机。
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
internal static class NCardUpdateVisualsGuardPatch
{
    /// <summary>同一个坏纹理每次刷新都会抛，避免刷屏；记前若干条足够定位。</summary>
    private static int _reported;

    [HarmonyFinalizer]
    private static Exception? RecoverFromDisposedTexture(Exception? __exception)
    {
        if (__exception is not ObjectDisposedException) return __exception;

        if (Interlocked.Increment(ref _reported) <= 20)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] NCard.UpdateVisuals 遇到已释放的纹理（多半是第三方卡面模组，已跳过本次卡面刷新）: " +
                $"{__exception.Message}");
        }

        return null;   // 吞掉：卡面显示可能不完整，但出牌/抽牌/回合循环继续。
    }
}
