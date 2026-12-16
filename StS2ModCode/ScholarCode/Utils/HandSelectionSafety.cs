using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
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

    // 兼容其他模组仍把守藏卡面送进 PlayContainer 的情况。只处理本地的原节点，
    // 不接管已排队、拖动中或被选牌界面暂存的牌。
    public static void ReturnCardNodeToHand(Player owner, CardModel card)
    {
        try
        {
            if (!LocalContext.IsMe(owner) || card.Owner != owner || card.Pile?.Type != PileType.Hand) return;
            if (NCombatRoom.Instance?.Ui is not { Hand: { } hand } ui || !hand.IsInsideTree()) return;

            var node = NCard.FindOnTable(card);
            if (!GodotObject.IsInstanceValid(node) || node!.IsQueuedForDeletion() || node.Model != card) return;
            var holder = hand.GetCardHolder(card);
            if (holder != null && node.GetParent() == holder)
            {
                if (!node.Visible) node.Visible = true;
                return;
            }
            if (node.GetParent() != ui.PlayContainer || !node.IsInsideTree()) return;
            if (holder != null && (holder.CardNode != node || !holder.IsInsideTree() || holder.IsQueuedForDeletion()))
                return;

            node.PlayPileTween?.Kill();
            node.PlayPileTween = null;
            if (holder == null)
                holder = hand.Add(node);
            else
                node.Reparent(holder, keepGlobalTransform: false);

            // Reparent 默认保留全局坐标。必须在挂回以后恢复手牌槽的局部变换。
            if (holder.CardNode != node || node.GetParent() != holder) return;
            node.Position = Vector2.Zero;
            node.Rotation = 0f;
            node.Scale = Vector2.One;
            node.Visible = true;
            if (holder is NHandCardHolder handHolder) handHolder.UpdateCard();
            hand.ForceRefreshCardIndices();
            MainFile.Logger.Info($"[{MainFile.ModId}] 守藏结束后恢复手牌节点 {card.Id.Entry}");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 守藏结束后恢复手牌节点失败: {e.Message}");
        }
    }
}
