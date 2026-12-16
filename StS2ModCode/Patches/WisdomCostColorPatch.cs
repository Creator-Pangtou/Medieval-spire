using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.addons.mega_text;
using StS2Mod.ScholarCode.Cards;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// **受智慧影响的费用数字染蓝**（炎爆术）。
///
/// 设计稿口径：法术牌里受智慧影响的数值统一蓝色——卡面描述里的数字用 `[blue]...[/blue]` 解决，
/// 但**费用那个数字**是引擎自己画的 Label（`NCard.%EnergyLabel`），没有文案可写，只能补丁改色。
///
/// 挂点 `NCard.UpdateVisuals(PileType, CardPreviewMode)` 的 postfix：本体刚在
/// `UpdateEnergyCostVisuals → UpdateEnergyCostColor` 里按"够不够钱/被减费"重写过颜色，
/// 我们在这之后覆盖成蓝色。条件只看 `ScholarCard.WisdomAffectsCost`，别的卡完全不受影响。
///
/// 注：卡牌选择界面里的 `SetPretendCardCanBePlayed` 会单独再刷一次费用颜色（不走 UpdateVisuals），
/// 那一刻蓝色会暂时丢回默认色——只在选择界面出现，卡面本体不受影响。
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals), new[] { typeof(PileType), typeof(CardPreviewMode) })]
internal static class WisdomCostColorPatch
{
    /// <summary>
    /// 费用数字的填充色：比描述里的 `[blue]`（StsColors.blue = #87CEEB）再亮一档，
    /// 压在淡紫色费用球上才不会糊。
    /// </summary>
    private static readonly Color WisdomCostFill = new("8FE3FF");

    /// <summary>
    /// 费用数字的**描边色**：淡紫球 + 淡蓝字的组合原本靠卡池的深紫描边（#241033）区分度很低，
    /// 换成饱和深海军蓝后数字边缘会"绷"出来，形成高亮感。想更亮/更暗只改这两个常量。
    /// </summary>
    private static readonly Color WisdomCostOutline = new("123B7A");

    [HarmonyPostfix]
    private static void TintCostBlue(NCard __instance)
    {
        if (__instance.Model is not ScholarCard { WisdomAffectsCost: true }) return;
        if (__instance.GetNodeOrNull<MegaLabel>("%EnergyLabel") is not { } label) return;

        label.AddThemeColorOverride("font_color", WisdomCostFill);
        label.AddThemeColorOverride("font_outline_color", WisdomCostOutline);
    }
}
