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

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 终焉自带「王室认证」（<see cref="RoyallyApproved"/>），但**百科里显示的是典范模型**——
/// 典范卡不能挂真实附魔（`CardModel.Enchantment` 恒为 null），所以 `NCard` 的
/// 附魔小标签页在百科里永远是隐藏的（`UpdateEnchantmentVisuals` 的空分支）。
///
/// 这里在它后面补显示：模型是终焉且**没有真实附魔**时，把附魔标签页显示成
/// 王室认证的图标（实机里终焉由 `AfterCreated` 挂真附魔，走本体逻辑，本补丁不介入）。
/// 只在「已解锁且已见过」的可见卡面显示，避免提前剧透未解锁卡的内容。
/// </summary>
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
    private static void ShowRoyalStamp(NCard __instance)
    {
        if (__instance.Model is not Finality card) return;
        if (card.Enchantment is not null) return;
        if (__instance.Visibility != ModelVisibility.Visible) return;

        EnchantmentModel royal = ModelDb.Enchantment<RoyallyApproved>();

        __instance.EnchantmentTab.Visible = true;
        IconRef(__instance).Texture = royal.Icon;

        MegaLabel label = LabelRef(__instance);
        label.Visible = royal.ShowAmount;
        if (royal.ShowAmount)
        {
            label.SetTextAutoSize(royal.DisplayAmount.ToString());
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
        if (__instance is not Finality card || card.Enchantment is not null ||
            (card.IsMutable && card.Owner is not null)) return;
        var keywords = card.Keywords;
        if (!keywords.Contains(CardKeyword.Retain))
            __result = CardKeyword.Retain.GetCardText() + "\n" + __result;
        if (!keywords.Contains(CardKeyword.Innate))
            __result = CardKeyword.Innate.GetCardText() + "\n" + __result;
    }
}
