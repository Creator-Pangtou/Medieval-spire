using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 「神授之术」授予的光环是自定义关键词，游戏不会像内置关键词那样自动往描述里补字。
/// 这里给 generic aura 的卡面描述开头补一行「光环。」，位置与原生光环牌一致。
///
/// 原生 <see cref="PaladinAuraCard"/> 的本地化描述本来就以「光环。」开头，跳过；
/// canonical（图鉴/奖励预览）没有 GenericAura state，也跳过。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForPile),
    new[] { typeof(PileType), typeof(Creature) })]
internal static class GenericAuraDescriptionPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
    {
        try
        {
            if (__instance.IsCanonical) return;
            if (__instance is PaladinAuraCard) return;
            if (GenericAura.StateFor(__instance) == null) return;

            string prefix = new LocString("card_keywords", "STS2MOD-AURA.cardPrefix").GetFormattedText();
            if (!string.IsNullOrEmpty(__result)
                && __result.StartsWith(prefix, StringComparison.Ordinal))
            {
                return;
            }

            __result = string.IsNullOrEmpty(__result)
                ? prefix
                : prefix + "\n" + __result;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] generic aura description prefix failed: {e.Message}");
        }
    }
}
