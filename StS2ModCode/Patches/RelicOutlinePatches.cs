using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.InspectScreens;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using StS2Mod.BardCode.Relics;
using StS2Mod.PaladinCode.Relics;
using StS2Mod.ScholarCode.Relics;
using StS2Mod.StS2ModCode.Relics;
using StS2Mod.ThiefCode.Relics;

namespace StS2Mod.StS2ModCode.Patches;

// 升级遗物仍归原角色池。只恢复图鉴已发现条目的原版默认描边。
[HarmonyPatch(typeof(NRelicCollectionEntry), nameof(NRelicCollectionEntry._Ready))]
internal static class UpgradedStarterOutlinePatch
{
    private static void Postfix(NRelicCollectionEntry __instance, Control ____relicNode)
    {
        if (__instance.ModelVisibility == ModelVisibility.Visible &&
            __instance.relic is (Guqin or HolyLightBlessing or RefinedRemedy or Masterwork or GoddessFavor) &&
            ____relicNode is NRelic node)
            node.Outline.SelfModulate = new Color(0f, 0f, 0f, 128f / 255f);
    }
}

// 详情页只有大图。给本模组的大图衬一层现有白色遮罩，切换条目时复用。
[HarmonyPatch(typeof(NInspectRelicScreen), "UpdateRelicDisplay")]
internal static class RelicDetailOutlinePatch
{
    private const string Directory = MainFile.ResPath + "/images/relics/";
    private const string Big = Directory + "big/";
    private const string Layer = "MedievalRelicOutline";

    private static void Postfix(TextureRect ____relicImage)
    {
        var icon = ____relicImage;
        var outline = icon.GetNodeOrNull<TextureRect>(Layer);
        if (outline != null) outline.Hide();

        var path = icon.Texture?.ResourcePath;
        if (path == null || !path.StartsWith(Big, StringComparison.Ordinal) ||
            !path.EndsWith(".png", StringComparison.Ordinal)) return;
        var maskPath = Directory + path[Big.Length..^4] + "_outline.png";
        if (!ResourceLoader.Exists(maskPath)) return;
        var mask = GD.Load<Texture2D>(maskPath);
        if (mask == null) return;

        if (outline == null)
        {
            outline = new TextureRect
            {
                Name = Layer,
                ShowBehindParent = true,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                SelfModulate = new Color(0f, 0f, 0f, 128f / 255f)
            };
            icon.AddChild(outline);
            // 主体在小图和大图中分别占 115/128 和 240/256，按比例对齐。
            const float bleed = (240f / 230f - 1f) / 2f;
            outline.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            outline.SetAnchor(Side.Left, -bleed, true);
            outline.SetAnchor(Side.Top, -bleed, true);
            outline.SetAnchor(Side.Right, 1f + bleed, true);
            outline.SetAnchor(Side.Bottom, 1f + bleed, true);
        }

        outline.StretchMode = icon.StretchMode;
        outline.Texture = mask;
        outline.Show();
    }
}
