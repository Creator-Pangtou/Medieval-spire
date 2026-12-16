using System;
using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 未竟之路**全屏预览**（<see cref="NInspectCardScreen"/>，卡牌库 / 牌堆视图 / 商店点开的大卡）的额外 hover。
///
/// 本体在 <c>UpdateCardDisplay</c> 里用 <c>cardModel2.HoverTips</c> 建一组 hover：
/// 「荣耀」关键词 + 磨炼 / 屠杀 两张卡的预览。两条分支的奖励分别给**韧性**（磨炼）与
/// **力量**（屠杀），但这两个关键词本身没有解释——这里在这张卡的全屏预览里补上两条
/// 文本 hover，帮助玩家读懂分支卡的效果。
///
/// 只作用于 <see cref="UnfinishedPath"/>：其它卡保持本体行为。
/// 实现方式：postfix 里把刚建好的那组 hover 移除，再按原样（同一锚点、同一对齐）
/// 重建一份「本体 HoverTips + 韧性 + 力量」。`NHoverTipSet.Remove` 会 QueueFree 旧组，
/// 不会残留；重建发生在同一帧内，视觉上无闪烁。
///
/// 注意：**不**动卡牌悬浮（手牌/牌库）的整条任务线 hover——那里由
/// <see cref="UnfinishedPathHoverTipsPatch"/> 接管，保持紧凑的 8 张卡预览。
/// </summary>
[HarmonyPatch(typeof(NInspectCardScreen), "UpdateCardDisplay")]
internal static class UnfinishedPathInspectHoverPatch
{
    private static readonly System.Reflection.FieldInfo? CardField =
        AccessTools.Field(typeof(NInspectCardScreen), "_card");

    private static readonly System.Reflection.FieldInfo? HoverTipRectField =
        AccessTools.Field(typeof(NInspectCardScreen), "_hoverTipRect");

    [HarmonyPostfix]
    private static void Postfix(NInspectCardScreen __instance)
    {
        try
        {
            if (CardField?.GetValue(__instance) is not NCard node) return;
            if (node.Model is not UnfinishedPath card) return;
            if (HoverTipRectField?.GetValue(__instance) is not Control rect) return;

            List<IHoverTip> tips = [.. card.HoverTips];
            tips.Add(HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity));
            tips.Add(HoverTipFactory.FromPower<StrengthPower>());

            // 本体刚在 UpdateCardDisplay 里建过一组；先撤掉再按同一锚点/对齐重建。
            NHoverTipSet.Remove(__instance);
            NHoverTipSet.CreateAndShow(__instance, tips)
                ?.SetAlignment(rect, HoverTip.GetHoverTipAlignment(__instance));
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] UnfinishedPath inspect hover tips failed: {e.Message}");
        }
    }
}
