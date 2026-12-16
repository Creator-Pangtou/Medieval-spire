using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 未竟之路的整条任务线 hover。
///
/// 卡片悬浮（手牌/牌库等 <see cref="NCardHolder"/>）时，把 `Model.HoverTips` 里的
/// 文本提示（荣耀关键词 + 自动追加的「不可打出」）原样保留，卡牌预览换成整条线的 8 张：
///   上排（正线）：磨炼 → 信念 → 突破自我 → 神圣之躯
///   下排（负线）：屠杀 → 傲慢 → 抛弃圣光 → 堕落之魂
///
/// 只接管 <see cref="NCardHolder"/> 的悬浮；图鉴/卡牌库详情仍用模型自带的
/// 「荣耀 + 磨炼 + 屠杀」，不会出现 8 张竖排长条。
/// </summary>
[HarmonyPatch(typeof(NCardHolder), "CreateHoverTips")]
internal static class UnfinishedPathHoverTipsPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NCardHolder __instance)
    {
        try
        {
            if (__instance.CardModel is not UnfinishedPath card) return true;

            // 文本提示保留；卡牌预览按行序重建（RemoveDupes 按 Id 去重，顺序不变）。
            List<IHoverTip> tips = [.. card.HoverTips.Where(tip => tip is HoverTip)];
            tips.AddRange(ChainTips());

            NHoverTipSet.CreateAndShow(__instance, tips)?.SetAlignmentForCardHolder(__instance);
            return false;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] UnfinishedPath hover tips failed: {e.Message}");
            return true;
        }
    }

    /// <summary>卡牌预览的展示顺序 = 行序：上排正线 4 张，下排负线 4 张。</summary>
    private static IEnumerable<IHoverTip> ChainTips()
    {
        yield return HoverTipFactory.FromCard<Tempering>();
        yield return HoverTipFactory.FromCard<Faith>();
        yield return HoverTipFactory.FromCard<SelfTranscendence>();
        yield return HoverTipFactory.FromCard<DivineBody>();
        yield return HoverTipFactory.FromCard<Massacre>();
        yield return HoverTipFactory.FromCard<Squander>();
        yield return HoverTipFactory.FromCard<AbandonHolyLight>();
        yield return HoverTipFactory.FromCard<FallenSoul>();
    }
}

/// <summary>
/// 把 <see cref="NHoverTipCardContainer"/> 的 8 张卡牌预览从默认竖排改成 2 排 × 4。
///
/// 本体没有横向/换行布局（`LayoutResizeAndReposition` 恒为竖排），所以这里在
/// <see cref="NHoverTipSet.SetAlignmentForCardHolder"/> 之后重新摆位：
///   · 每张缩放 <see cref="CardScale"/>（300×422 → 180×253），两排刚好放得下；
///   · 以 holder 的 Hitbox 为锚点居中放在卡牌上方，上方不够就放下方，最后钳进视口；
///   · 容器是 hover set 的子节点，set 整体跟随 owner，所以卡片移动时网格会跟着走。
/// </summary>
[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.SetAlignmentForCardHolder))]
internal static class UnfinishedPathHoverLayoutPatch
{
    private const int PerRow = 4;
    private const float CardScale = 0.6f;
    private const float Gap = 8f;
    private const float Margin = 8f;

    [HarmonyPostfix]
    private static void Postfix(NHoverTipSet __instance, NCardHolder holder)
    {
        try
        {
            if (holder.CardModel is not UnfinishedPath) return;
            if (__instance.GetNodeOrNull<Control>("cardHoverTipContainer") is not { } container) return;

            List<Control> cards = container.GetChildren().OfType<Control>().ToList();
            if (cards.Count != PerRow * 2) return;

            float width = cards[0].Size.X * CardScale;
            float height = cards[0].Size.Y * CardScale;

            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / PerRow;
                int col = i % PerRow;

                cards[i].PivotOffset = Vector2.Zero;
                cards[i].Scale = new Vector2(CardScale, CardScale);
                cards[i].Position = new Vector2(
                    col * (width + Gap),
                    row * (height + Gap));
            }

            Vector2 gridSize = new(
                PerRow * width + (PerRow - 1) * Gap,
                2f * height + Gap);
            container.Size = gridSize;

            Control hitbox = holder.Hitbox;
            Vector2 hitPosition = hitbox.GlobalPosition;
            Vector2 hitSize = hitbox.Size * hitbox.Scale * holder.Scale;
            Vector2 viewport = __instance.GetViewportRect().Size;

            float x = hitPosition.X + hitSize.X * 0.5f - gridSize.X * 0.5f;
            float y = hitPosition.Y - gridSize.Y - 24f;
            if (y < Margin)
            {
                y = hitPosition.Y + hitSize.Y + 24f;
            }

            x = Mathf.Clamp(x, Margin, Mathf.Max(Margin, viewport.X - gridSize.X - Margin));
            y = Mathf.Clamp(y, Margin, Mathf.Max(Margin, viewport.Y - gridSize.Y - Margin));
            container.GlobalPosition = new Vector2(x, y);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] UnfinishedPath hover layout failed: {e.Message}");
        }
    }
}
