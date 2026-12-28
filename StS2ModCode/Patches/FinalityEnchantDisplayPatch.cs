using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.addons.mega_text;
using StS2Mod.ScholarCode.Cards;
using TrainerMod.Content.Cards;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>图鉴预览默认附魔。已有实际附魔时由游戏负责显示。</summary>
[HarmonyPatch(typeof(NCard), "UpdateEnchantmentVisuals")]
internal static class FinalityEnchantDisplayPatch
{
    private static readonly AccessTools.FieldRef<NCard, TextureRect> IconRef =
        AccessTools.FieldRefAccess<NCard, TextureRect>("_enchantmentIcon");

    private static readonly AccessTools.FieldRef<NCard, MegaLabel> LabelRef =
        AccessTools.FieldRefAccess<NCard, MegaLabel>("_enchantmentLabel");

    /// <summary>本体私有方法：把附魔标签页按 Normal/Disabled 状态调色。</summary>
    private static readonly MethodInfo? SetStatusMethod =
        AccessTools.Method(typeof(NCard), "SetEnchantmentStatus");

    [HarmonyPostfix]
    private static void ShowDefaultEnchantment(NCard __instance)
    {
        var card = __instance.Model;
        if (card is not (Finality or ReserveFood) || card.Enchantment is not null) return;
        if (__instance.Visibility != ModelVisibility.Visible) return;
        if (card is ReserveFood && card.IsMutable && card.Owner is not null) return;

        EnchantmentModel enchantment = card is ReserveFood
            ? ModelDb.Enchantment<Adroit>()
            : ModelDb.Enchantment<RoyallyApproved>();

        __instance.EnchantmentTab.Visible = true;
        IconRef(__instance).Texture = enchantment.Icon;

        MegaLabel label = LabelRef(__instance);
        label.Visible = enchantment.ShowAmount;
        if (enchantment.ShowAmount)
        {
            int amount = card is ReserveFood ? ReserveFood.AdroitAmount : enchantment.DisplayAmount;
            label.SetTextAutoSize(amount.ToString());
        }

        SetStatusMethod?.Invoke(__instance, [EnchantmentStatus.Normal]);
    }
}

// Both library and upgrade previews use the normal card description formatter.
// Fill in the missing keyword lines without adding gameplay keywords to the model.
[HarmonyPatch]
internal static class FinalityRoyalKeywords
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Targets()
    {
        yield return AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForPile),
            [typeof(PileType), typeof(Creature)]);
        yield return AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForUpgradePreview));
    }

    [HarmonyPostfix]
    private static void ShowKeywords(CardModel __instance, ref string __result)
    {
        if (__instance is ReserveFood food && food.Enchantment is null &&
            (!food.IsMutable || food.Owner is null))
        {
            var preview = ModelDb.Enchantment<Adroit>().ToMutable();
            preview.Card = food.IsMutable ? food : food.ToMutable();
            preview.Amount = ReserveFood.AdroitAmount;
            preview.RecalculateValues();
            if (preview.DynamicExtraCardText is { } text)
                __result += "\n[purple]" + text.GetFormattedText() + "[/purple]";
            return;
        }
        if (__instance is not Finality card || card.Enchantment is not null ||
            (card.IsMutable && card.Owner is not null)) return;
        var keywords = card.Keywords;
        if (!keywords.Contains(CardKeyword.Retain))
            __result = CardKeyword.Retain.GetCardText() + "\n" + __result;
        if (!keywords.Contains(CardKeyword.Innate))
            __result = CardKeyword.Innate.GetCardText() + "\n" + __result;
    }
}
