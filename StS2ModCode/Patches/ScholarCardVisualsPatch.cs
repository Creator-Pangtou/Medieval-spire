using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 手牌里的**法术支付提示**：需要透支能量时，把"可以打出"那圈**高亮描边**染成紫色
/// （<see cref="ScholarCard.NeedsOverdraft"/>）。
/// </summary>
///
/// 严格说这不是"卡框"：卡框是 `NCard.%Frame`（卡池 shader 上色），而这里改的是
/// `NCard.CardHighlight` —— 本体在 <c>NHandCardHolder.UpdateCard</c> 里按
/// "可打出 = playableColor（青）/ 金光 = gold / 红光 = red" 设置的那层描边。
/// 于是在 <c>UpdateCard</c> 的 postfix 里把它覆盖成紫色即可；条件不成立时不碰，
/// 本体每次都会先写好默认色，所以不需要"还原"。
///
/// 只在手牌 holder 上生效（抽牌堆/图鉴/奖励界面走别的 holder，不会触发）。
/// </summary>
[HarmonyPatch(typeof(NHandCardHolder), nameof(NHandCardHolder.UpdateCard))]
internal static class ScholarCardVisualsPatch
{
    /// <summary>透支时的描边色：亮紫。本体三色分别是青 (0,0.957,0.988)、金 (1,0.784,0)、红 (0.83,0,0.33)。</summary>
    private static readonly Color OverdraftHighlight = new(0.72f, 0.35f, 1f, 0.98f);

    [HarmonyPostfix]
    private static void TintHighlightForOverdraft(NHandCardHolder __instance)
    {
        if (__instance.CardNode is not { } node) return;
        if (node.Model is not { } card) return;
        if (node.CardHighlight is not { } highlight) return;

        if (!SpellRules.NeedsOverdraft(card)) return;
        highlight.Modulate = OverdraftHighlight;
    }
}
