using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环触发时的“声明”动画：在屏幕中央短暂浮现对应的光环牌，再淡出。
/// 只在本机拥有者客户端显示（多人时别人的光环不在自己屏幕上弹）。
/// 不产生 CardPlay，不影响光环效果/出牌计数。
/// </summary>
internal static class AuraAnnouncement
{
    public static async Task ShowAsync(CardModel aura)
    {
        if (!LocalContext.IsMine(aura)) return;
        if (NCombatRoom.Instance?.CombatVfxContainer is not { } container) return;

        NCard? node = NCard.Create(aura);
        if (node == null) return;

        container.AddChildSafely(node);
        node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
        node.GlobalPosition = (node.GetViewportRect().Size - node.Size) * 0.5f + new Vector2(0f, -60f);
        node.Scale = Vector2.One * 0.6f;
        node.Modulate = new Color(1f, 1f, 1f, 0f);

        Tween show = node.CreateTween().SetParallel();
        show.TweenProperty(node, "scale", Vector2.One, 0.12f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        show.TweenProperty(node, "modulate", Colors.White, 0.12f);

        await Cmd.CustomScaledWait(0.18f, 0.3f);

        Tween hide = node.CreateTween().SetParallel();
        hide.TweenProperty(node, "modulate", new Color(1f, 1f, 1f, 0f), 0.12f);
        hide.TweenProperty(node, "scale", Vector2.One * 0.9f, 0.12f);

        await Cmd.CustomScaledWait(0.12f, 0.2f);

        // ⚠️ 必须先把两条 Tween 杀掉再回池（2026-11-16 玩家复报「卡牌还是看不见」）。
        // QueueFreeSafely 对池化 NCard 只是**立刻移出场景树**、下一帧才 NodePool.Free 入池；
        // 而 Tween 是绑在节点上的：节点出树 ≠ Tween 停止（出树时暂停，重新入树继续跑）。
        // 快进模式（Fast/Instant）下上面两个 CustomScaledWait 会缩到 0.12s/0，
        // hide 那条 0.12s 的淡出往往还没跑完——节点带着**活着的 Tween** 进池，
        // 下次被别的界面（手牌/奖励/图鉴）取走并 AddChild 后，Tween 恢复运行，
        // 把刚借到的那张卡一路淡到 modulate 0、同时缩到 0.9：卡还在、能 hover，
        // 但整张看不见。这正是「池化重置补了两次还是复现」的根因。
        if (GodotObject.IsInstanceValid(node))
        {
            try
            {
                if (GodotObject.IsInstanceValid(show)) show.Kill();
                if (GodotObject.IsInstanceValid(hide)) hide.Kill();
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] aura announcement tween kill failed: {e.Message}");
            }

            // 回池前还原显示状态（本体 OnReturnedFromPool 的重置包在 IsNodeReady() 里，
            // 节点出树后会被整体跳过，见 NCardPoolResetPatch；双保险）。
            node.Modulate = Colors.White;
            node.Scale = Vector2.One;
            node.Visible = true;
            if (node.Body is { } body)
            {
                body.Modulate = Colors.White;
                body.Visible = true;
            }
        }
        node.QueueFreeSafely();
    }
}
