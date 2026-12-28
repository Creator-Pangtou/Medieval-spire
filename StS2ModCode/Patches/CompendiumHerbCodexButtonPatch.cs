using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 百科（NCompendiumSubmenu）底部新增「药材图鉴」按钮（2026-12-03 作者指定：放在「角色数据」左边）。
///
/// 做法：`_Ready` 后克隆「角色数据」按钮（同款 NCompendiumBottomButton 场景节点），插到它前面；
///  · 克隆时**不复制信号/组**，避免把 Statistics 的 Released 一起带过来；
///  · 复制 BgPanel 的 ShaderMaterial（否则和新按钮共用参数，悬停会一起亮）；
///  · 图标用治愈草图标（images/spices/healing_herb.png）；
///  · 文案走 main_menu_ui 表 `COMPENDIUM_HERB_CODEX.title`（SetLocalization 的键规则）；
///  · 点击打开 <see cref="HerbCodexScreen"/>（挂在百科子菜单上的全屏模态，Esc 退回）。
///
/// 0.114 的 BottomRow 比 0.111 多一个 AchievementsButton——这里按「StatisticsButton 的位置」插，
/// 两个版本都能工作；找不到节点就静默跳过（不影响百科本体）。
/// </summary>
[HarmonyPatch(typeof(NCompendiumSubmenu), "_Ready")]
internal static class CompendiumHerbCodexButtonPatch
{
    private const string ButtonName = "HerbCodexButton";

    [HarmonyPostfix]
    private static void Postfix(NCompendiumSubmenu __instance)
    {
        try
        {
            AddEntry(__instance, ButtonName, "COMPENDIUM_HERB_CODEX",
                SpiceModel.TryLoadIcon(ModelDb.GetId<HealingHerbSpice>()), () => OpenCodex(__instance));
            if (StS2Mod.ThiefCode.Config.ThiefConfig.EnableTrainer)
                AddEntry(__instance, "BeastCodexButton", "COMPENDIUM_BEAST_CODEX",
                    GD.Load<Texture2D>(TrainerMod.Content.Relics.BoneWhistle.BeastIcon), () =>
                    {
                        if (!__instance.HasNode("BeastCodexScreen"))
                            __instance.AddChild(new TrainerMod.UI.BeastCodexScreen());
                    });
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] Codex entry: {e.Message}");
        }
    }

    private static void AddEntry(NCompendiumSubmenu submenu, string name, string key, Texture2D? texture, Action open)
    {
        Control? statistics = submenu.GetNodeOrNull<Control>("%StatisticsButton");
        if (statistics?.GetParent() is not HBoxContainer row) return;
        if (row.GetNodeOrNull<Control>(name) != null) return;

        if (statistics.Duplicate((int)(Node.DuplicateFlags.UseInstantiation | Node.DuplicateFlags.Scripts))
            is not NCompendiumBottomButton bottomButton)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 百科药材图鉴：克隆底部按钮失败（类型不匹配），本次跳过。");
            return;
        }
        Control button = bottomButton;
        button.Name = name;

        //ShaderMaterial 是共享资源：复制一份，避免与「角色数据」的悬停高亮联动。
        if (button.GetNodeOrNull<Control>("BgPanel") is { Material: not null } bgPanel)
        {
            bgPanel.Material = (Material)bgPanel.Material.Duplicate();
        }

        if (button.GetNodeOrNull<TextureRect>("Icon") is { } icon
            && texture is { } iconTex)
        {
            icon.Texture = iconTex;
            icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        }

        row.AddChild(button);
        row.MoveChild(button, statistics.GetIndex());

        bottomButton.SetLocalization(key);
        bottomButton.Connect(NClickableControl.SignalName.Released,
            Callable.From<NButton>(_ => open()));

        //键盘/手柄焦点：插在 Statistics 左边，并修正相邻按钮的左右邻居。
        if (row.GetNodeOrNull<Control>(ButtonName) is { } herb && herb != button)
        {
            herb.FocusNeighborRight = button.GetPath();
            button.FocusNeighborLeft = herb.GetPath();
        }
        else button.FocusNeighborLeft = button.GetPath();
        button.FocusNeighborRight = statistics.GetPath();
        button.FocusNeighborTop = button.GetPath();
        button.FocusNeighborBottom = button.GetPath();
        statistics.FocusNeighborLeft = button.GetPath();
    }

    private static void OpenCodex(NCompendiumSubmenu submenu)
    {
        try
        {
            if (submenu.GetNodeOrNull<Control>("HerbCodexScreen") != null) return;
            submenu.AddChild(new HerbCodexScreen());
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴打开失败: {e.Message}");
        }
    }
}
