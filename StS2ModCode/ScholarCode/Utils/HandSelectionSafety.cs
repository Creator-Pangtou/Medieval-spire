using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ScholarCode.Utils;

/// <summary>
/// 手牌选牌结束后的兜底：选中的牌若在手牌 UI 里找不到 holder（节点丢了），
/// 按模型重建一个节点补进手牌。只处理本地玩家的手牌。
///
/// 从 <c>BookmarkToken</c> 抽出，书签 / 门道（KnackPower）/ 跃迁术（Teleport）共用。
/// 2026-12-06 玩家日志里「选中的牌飘在屏幕中间、不能使用，但模型仍在手牌（守藏照常触发）」
/// 就是选牌收尾没把节点还回来；这里做最后一道兜底。
/// </summary>
internal static class HandSelectionSafety
{
    public static void RestoreMissingHandNodes(Player owner, IEnumerable<CardModel> cards)
    {
        if (!LocalContext.IsMe(owner)) return;
        if (NCombatRoom.Instance?.Ui.Hand is not { } hand) return;

        foreach (CardModel card in cards)
        {
            try
            {
                if (card.Pile?.Type != PileType.Hand) continue;
                if (hand.GetCardHolder(card) != null) continue;

                if (NCard.Create(card) is { } node)
                {
                    hand.Add(node);
                    MainFile.Logger.Info(
                        $"[{MainFile.ModId}] 选牌后补回缺失的手牌节点 {card.Id.Entry}");
                }
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] 选牌后补手牌节点失败: {e.Message}");
            }
        }
    }

    /// <summary>
    /// 「卡牌思考中」暂停视觉的收尾：把被挪到出牌区的<B>手牌</B>节点送回原来的手牌 holder。
    ///
    /// 背景（2026-12-10 玩家日志 + 截图：全知形态卡在屏幕中间）：
    /// 手牌里的牌触发需要选牌的钩子（例：全知形态守藏选择抽牌堆 1 张）时，引擎的
    /// `BeforeActionPausedForPlayerChoice` 会把**这张牌的节点**缩小、挪到出牌区（思考中动画）；
    /// 恢复时 `NCardPlayQueue.ReAddCardAfterPlayerChoice` 把节点 **reparent 到 PlayContainer**
    /// 并 `AnimCardToPlayPile()`——它假设接下来一定有真正的「出牌流程」把牌送去结果堆。
    /// 但这条链是 `GenericHookGameAction`（守藏触发），没有出牌流程，于是模型留在手牌、
    /// 节点却永远停在屏幕中央（就是玩家看到的"卡在屏幕中间"）。
    ///
    /// 这里在选牌钩子结束后把节点送回原 holder（没有 holder 时用现有节点重建一个，
    /// 不会产生副本），并取消那条飞向出牌区的补间。只处理本地玩家。
    /// </summary>
    public static void ReturnCardNodeToHand(Player owner, CardModel card)
    {
        if (!LocalContext.IsMe(owner)) return;
        if (NCombatRoom.Instance?.Ui.Hand is not { } hand) return;

        try
        {
            if (card.Pile?.Type != PileType.Hand) return;

            NCard? node = NCard.FindOnTable(card);
            if (node is null) return;

            NCardHolder? holder = hand.GetCardHolder(card);
            if (holder != null && node.GetParent() == holder) return; // 本来就在手牌，无需处理

            // 取消 ReAddCardAfterPlayerChoice 起的那条「飞向出牌区」补间（位置/缩放）。
            node.PlayPileTween?.FastForwardToCompletion();
            node.PlayPileTween = null;
            node.Position = Vector2.Zero;
            node.Scale = Vector2.One;

            if (holder != null)
            {
                node.Reparent(holder);
                if (holder is NHandCardHolder handHolder) handHolder.UpdateCard();
            }
            else
            {
                // holder 已被清理：用现有节点重建 holder（hand.Add 不会新建 NCard）。
                hand.Add(node);
            }

            hand.ForceRefreshCardIndices();
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 选牌后把卡牌节点送回手牌 {card.Id.Entry}");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 选牌后送回手牌节点失败: {e.Message}");
        }
    }
}
