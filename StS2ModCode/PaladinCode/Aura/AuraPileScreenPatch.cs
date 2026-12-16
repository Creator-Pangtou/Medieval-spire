using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.addons.mega_text;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环牌堆详情页：
///   · 底部说明写成「光环牌堆」；
///   · 每张光环的卡面描述末尾追加「剩余 X 回合」。
///
/// 本体 <see cref="NCardPileScreen"/> 对未知 PileType 会隐藏底部标签，但牌格本身
/// 走 `NCardGrid.SetCards(..., customPileType, ...)` 是安全的。
/// </summary>
[HarmonyPatch(typeof(NCardPileScreen), "_Ready")]
internal static class AuraPileScreenReadyPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCardPileScreen __instance)
    {
        try
        {
            if (__instance.Pile?.Type != AuraPile.Aura) return;

            var field = AccessTools.Field(typeof(NCardPileScreen), "_bottomLabel");
            if (field?.GetValue(__instance) is not MegaRichTextLabel label) return;

            label.Visible = true;
            label.Text = "[center]" + new LocString("aura_ui", "AURA_PILE.info").GetFormattedText() + "[/center]";
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] AuraPileScreenReadyPatch failed: {e.Message}");
        }
    }
}

/// <summary>
/// 只给**光环牌堆里**的光环卡追加剩余回合，不影响手牌/牌组里的同一张卡。
/// 本体 `NCard.UpdateVisuals` 会调用 `CardModel.GetDescriptionForPile(pileType, target)`，
/// 所以详情页每张牌都会显示自己的剩余回合数。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForPile),
    new[] { typeof(PileType), typeof(Creature) })]
internal static class AuraPileRemainingTurnsPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
    {
        try
        {
            // 图鉴/奖励界面是 canonical 模型，取 Pile 会抛 CanonicalModelException。
            if (__instance.IsCanonical) return;
            if (__instance.Pile?.Type != AuraPile.Aura) return;

            int? remaining = __instance is PaladinAuraCard aura
                ? aura.RemainingTurns
                : GenericAura.StateFor(__instance)?.RemainingTurns;
            if (remaining is null) return;

            LocString turns = new LocString("aura_ui", "AURA_PILE.remaining");
            turns.Add("Turns", remaining.Value);
            __result += "\n[gold]" + turns.GetFormattedText() + "[/gold]";
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] AuraPileRemainingTurnsPatch failed: {e.Message}");
        }
    }
}
