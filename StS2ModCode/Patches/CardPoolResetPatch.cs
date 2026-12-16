using System;
using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders; // NGridCardHolder
using StS2Mod.StS2ModCode;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 卡牌节点池（`NodePool&lt;NCard&gt;`）的显示状态兜底重置。
///
/// **2026-11-12 定位的「卡牌奖励里某张卡消失」根因**：
/// `NodePool.Free` 只是把节点收进 `_freeObjects`，而 `QueueFreeSafely` 在回池前会先
/// `RemoveChildSafely` 把节点**移出场景树**；下一次 `NodePool.Get` 调
/// `NCard.OnReturnedFromPool()` 时，本体那段重置整体包在 `if (IsNodeReady())` 里——
/// Godot 的 `is_node_ready()` 在节点离开场景树后为 false → **整段重置被跳过**。
/// 于是任何「淡出到透明再回收」的卡（本模组的光环声明动画 `AuraAnnouncement` 最典型，
/// 每次光环触发都跑；vanilla 的 `NCardFlyVfx` 也会把卡设成 Transparent）会把
/// `Modulate.A = 0`（以及缩放等）留给下一个使用者 —— 抽到这张池化节点的那一格奖励卡
/// 就变成"看不见但能点"。因为光环是圣骑士加入后才有的，所以表现为"有圣骑士以后才出现"。
///
/// 修复：在 `OnReturnedFromPool` 之后补一次**只针对显示状态**的兜底重置
/// （与本体那段相同的几个字段），不碰 Model/Visibility/Enchantment 等由本体在 ready 时处理的逻辑。
/// 纯 UI 状态，不影响存档与联机。
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.OnReturnedFromPool))]
internal static class NCardPoolResetPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCard __instance)
    {
        try
        {
            // 本体已跑过重置（节点在树内）时这些值本来就是干净的，赋值是幂等的。
            if (__instance.Modulate.A < 0.99f) __instance.Modulate = Colors.White;
            if (__instance.SelfModulate.A < 0.99f) __instance.SelfModulate = Colors.White;
            if (!__instance.Visible) __instance.Visible = true;
            if (__instance.Scale != Vector2.One) __instance.Scale = Vector2.One;
            if (__instance.Position != Vector2.Zero) __instance.Position = Vector2.Zero;
            if (__instance.Rotation != 0f) __instance.Rotation = 0f;

            // 2026-11-14 玩家报「每次抽到手上最右边一张牌都变白」：
            // 卡面特效（尤其是 Transform 的白色遮罩）是 `CardVfxContainer` 的子节点，
            // 本体 `OnFreedToPool` 不会清它；池化节点回池后带着残留遮罩，
            // 下一次抽牌复用时新牌就被盖成白的。节点已经离场，特效没有继续存在的意义，
            // 这里直接隐藏并延迟释放（隐藏是为了避免这一帧的新牌仍然闪白）。
            if (__instance.CardVfxContainer is { } vfx)
            {
                foreach (Node child in vfx.GetChildren())
                {
                    if (!GodotObject.IsInstanceValid(child)) continue;
                    if (child is CanvasItem canvasItem) canvasItem.Visible = false;
                    child.QueueFreeSafely();
                }
            }

            if (__instance.Body is { } body)
            {
                // 无条件还原：池化节点可能残留带颜色的 Body 调色（例如殒命暗影的淡紫），
                // alpha 恰好为 1 时旧条件不会重置。
                body.Modulate = Colors.White;
                if (!body.Visible) body.Visible = true;
                if (body.Scale != Vector2.One) body.Scale = Vector2.One;
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] card pool display reset failed: {e.Message}");
        }
    }
}

/// <summary>
/// 卡组/图鉴网格的 holder 显示状态兜底重置（2026-11-15）。
///
/// 玩家截图：卡组里某张卡**不显示**，但鼠标移到空位仍有 hover —— 说明 holder 还在，
/// 只是被透明化了。`NGridCardHolder` 与 `NCard` 一样走节点池，且它的
/// `OnReturnedFromPool` 也整段包在 `if (IsNodeReady())` 里；节点回池前已出树 →
/// 重置被跳过。卡牌图鉴（`IsCardLibrary`）的 `AnimateOut` 会把 holder 的
/// `modulate:a` 淡到 0，之后切回卡组/牌堆界面时复用到该 holder；`NCardGrid.InitGrid`
/// 只重设 Visible/Scale/Position，**不重设 Modulate** → 这一格卡片透明但 hover 正常。
/// 这里在 `OnReturnedFromPool` 之后无条件重置显示状态（不碰 CardModel/牌堆逻辑）。
/// </summary>
[HarmonyPatch(typeof(NGridCardHolder), nameof(NGridCardHolder.OnReturnedFromPool))]
internal static class NGridCardHolderPoolResetPatch
{
    [HarmonyPostfix]
    private static void Postfix(NGridCardHolder __instance)
    {
        try
        {
            if (__instance.Modulate.A < 0.99f) __instance.Modulate = Colors.White;
            if (!__instance.Visible) __instance.Visible = true;
            if (__instance.Scale != Vector2.One) __instance.Scale = Vector2.One;
            if (__instance.Position != Vector2.Zero) __instance.Position = Vector2.Zero;
            if (__instance.Rotation != 0f) __instance.Rotation = 0f;
            __instance.SetClickable(true);

            if (__instance.Hitbox is { } hitbox)
                hitbox.MouseDefaultCursorShape = Control.CursorShape.Arrow;

            if (__instance.CardLibraryStats is { } stats)
            {
                stats.Visible = false;
                stats.Modulate = Colors.White;
            }

            AccessTools.Field(typeof(NGridCardHolder), "_isPreviewingUpgrade")
                ?.SetValue(__instance, false);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] grid card holder display reset failed: {e.Message}");
        }
    }
}
