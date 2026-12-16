using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 卡牌奖励界面「偶发某张卡不可见」的守卫。
///
/// 症状（玩家 0.9.2 已存在，非本版引入）：三选一里偶尔有一张卡看不到，
/// 但**能点选、能拿到、悬停提示正常** —— 说明格子与 CardModel 都在，
/// 只是 <see cref="NCard"/> 这个节点没画出来。日志里没有任何异常。
///
/// 既然没有异常，就不能靠日志反推，改成主动体检：奖励界面的入场动画
/// （位置 0.5s、颜色 1.0s）结束后，逐张检查 holder 与 NCard 的
/// `Visible` / `Modulate` / `SelfModulate` / 位置 / 尺寸 / 是否在树里。
///   · 全部正常 → 什么都不做（正常玩家不会看到任何额外日志）；
///   · 有异常 → 打一条带完整状态的 warning（下次复现就能定位原因），
///     并把**卡节点自己的显示状态**恢复成"本该有的样子"。
///
/// ⚠️ **绝不修改 holder 的可见性/透明度**（2026-11-21 修，与 FoolMotion 的塔罗翻面兼容）：
/// 第三方奖励卡动画（如 FoolMotion 的 TarotCoverPiece/TarotFacePiece）会**故意暂时隐藏
/// 原版 holder**，用它自己的封面/正面片做翻面。旧版体检看到 `holder.Visible == false`
/// 就判定为异常并强制显示，结果原版卡面在塔罗封面下提前露出来、位置还错位。
/// 现在：
///   · holder 自己不可见 / 半透明 / 不在树里 → 视为第三方动画或入场动画，**直接跳过**（不警告、不修改）；
///   · holder 身上有原版结构之外的子节点 → 已被第三方接管，整张跳过；
///   · 只有 holder 完全正常、但 **卡节点**自己丢了显示状态时，才修卡节点。
///
/// ⚠️ **位置只记录、不矫正**（2026-11-11 修）：本体的 `NGridCardHolder.OnFocus`
/// 在鼠标悬停时会对 holder 调用 `MoveToFrontSafely()`——只改 `_cardRow` 的子节点顺序
/// （画到最前），**不改坐标**。如果体检时按"当前子节点顺序"重算坐标并摆回去，
/// 悬停过的那张就会和相邻卡**瞬间互换位置**（玩家报的"悬停一下两张卡换位"就是它）。
/// 所以：体检用的张数与顺序在 `RefreshOptions` 的 postfix 里**当场快照**，
/// 站位异常只写 warning，绝不移动 holder。
///
/// 只动**显示状态**，不碰 CardModel、不碰奖励逻辑，所以拿到的卡不会变。
/// </summary>
[HarmonyPatch(typeof(NCardRewardSelectionScreen), nameof(NCardRewardSelectionScreen.RefreshOptions))]
internal static class CardRewardVisibilityPatch
{
    /// <summary>入场动画最长 1.0 秒（modulate），等它彻底结束再体检。</summary>
    private const double CheckDelaySeconds = 1.2;

    /// <summary>本体布局口径：三张卡间距 350，整体以中心为原点。</summary>
    private const float CardSpacing = 350f;

    [HarmonyPostfix]
    private static void Postfix(NCardRewardSelectionScreen __instance)
    {
        try
        {
            // ⚠️ 当场快照，不能等 1.2 秒后再读子节点顺序：悬停会 MoveToFront 打乱顺序。
            List<NCardHolder> snapshot = GetRowHolders(__instance);
            TaskHelper.RunSafely(VerifyAsync(__instance, snapshot));
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] reward visibility check failed to start: {e.Message}");
        }
    }

    /// <summary>按"加入顺序"（= 奖励选项顺序）取当前行的 holder，滤掉待删除/已失效的节点。</summary>
    private static List<NCardHolder> GetRowHolders(NCardRewardSelectionScreen screen)
    {
        if (AccessTools.Field(typeof(NCardRewardSelectionScreen), "_cardRow")?.GetValue(screen)
            is not Control row)
        {
            return [];
        }

        return row.GetChildren()
            .OfType<NCardHolder>()
            .Where(h => GodotObject.IsInstanceValid(h) && !h.IsQueuedForDeletion())
            .ToList();
    }

    /// <summary>
    /// 原版 <c>grid_card_holder</c> 的结构：Hitbox + 运行时挂上的 NCard（+ 可选的卡牌库统计面板）。
    /// 出现其它直接子节点说明第三方（如 FoolMotion 的塔罗封面/正面片）已经接管了这个 holder，
    /// 显隐与层序由它负责，我们不要插手。
    /// </summary>
    private static bool HasForeignChild(NCardHolder holder)
    {
        foreach (Node child in holder.GetChildren())
        {
            if (child is NCard or NCardHolderHitbox or NCardLibraryStats) continue;
            return true;
        }

        return false;
    }

    private static async Task VerifyAsync(NCardRewardSelectionScreen screen, List<NCardHolder> holders)
    {
        try
        {
            await screen.ToSignal(
                screen.GetTree().CreateTimer(CheckDelaySeconds), SceneTreeTimer.SignalName.Timeout);

            if (!GodotObject.IsInstanceValid(screen)) return;
            if (holders.Count == 0) return;

            Vector2 origin = Vector2.Left * (holders.Count - 1) * CardSpacing * 0.5f;

            for (int i = 0; i < holders.Count; i++)
            {
                NCardHolder holder = holders[i];
                if (!GodotObject.IsInstanceValid(holder)) continue;

                // ⚠️ holder 自己隐藏/半透明/不在树里 → 多半是第三方翻面动画或入场动画。
                // **绝不在这里"修" holder**：FoolMotion 的塔罗翻面会故意隐藏原版 holder，
                // 强制显示会让原版卡面从封面下面提前露出来（2026-11-21 玩家截图）。
                if (!holder.Visible
                    || holder.Modulate.A < 0.99f
                    || !holder.IsInsideTree())
                {
                    continue;
                }

                // holder 身上出现原版结构之外的子节点 = 已被第三方接管（例如塔罗封面/正面片）。
                // 原版结构只有 Hitbox + 卡节点（+ 卡牌库统计面板），其余一律交给第三方管。
                if (HasForeignChild(holder)) continue;

                NCard? card = holder.CardNode;
                // ⚠️ 不要把 `card.Size.X < 1` 当作异常：奖励卡的 NCard 常态就是 size=(0,0)
                // （实测每一张如此，日志里 147/147 行都带这个值），加进去只会每次都误报刷屏。
                // ⚠️ 也不再把 `!holder.Visible` 算进来：holder 的显隐归第三方动画管。
                bool cardBad = card == null
                               || !GodotObject.IsInstanceValid(card)
                               || !card.Visible
                               || card.Modulate.A < 0.99f
                               || card.SelfModulate.A < 0.99f
                               || !card.IsInsideTree();
                // 只按快照顺序算期望位置；**只记日志不搬位置**（见类注释）。
                Vector2 expected = origin + Vector2.Right * CardSpacing * i;
                bool misplaced = holder.Position.DistanceTo(expected) > 1f;

                if (!cardBad && !misplaced) continue;

                string id = holder.CardModel?.Id.Entry ?? "<no-model>";
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] 奖励卡异常: idx={i} card={id} " +
                    $"holder(vis={holder.Visible}, a={holder.Modulate.A:F2}, inside={holder.IsInsideTree()}, " +
                    $"pos={holder.Position} expected={expected}, size={holder.Size}) " +
                    $"card(vis={card?.Visible}, a={card?.Modulate.A:F2}, self={card?.SelfModulate.A:F2}, " +
                    $"inside={card?.IsInsideTree()}, pos={card?.Position}, size={card?.Size})" +
                    (misplaced ? "（位置偏移只记录，不移动）" : ""));

                // 只恢复**卡节点自己**的显示状态；holder 已确认正常，且不碰坐标。
                if (card != null && GodotObject.IsInstanceValid(card))
                {
                    card.Visible = true;
                    card.Modulate = Colors.White;
                    card.SelfModulate = Colors.White;
                }
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] reward visibility check failed: {e.Message}");
        }
    }
}
