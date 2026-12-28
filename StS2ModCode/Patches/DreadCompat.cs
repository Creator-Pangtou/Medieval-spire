using System;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Character;
using StS2Mod.PaladinCode.Character;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.ThiefCode.Character;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 恐惧模式（Dread）视觉兼容层，只在 0.113+ 生效；0.111 没有 Dread 界面/属性，整体跳过。
///
/// 0.111 上不存在 <c>NDreadNameText</c>、<c>CharacterModel.DreadNameColor</c>，
/// 所以不能再用编译期 <c>override</c> 或 <c>typeof</c> 引用（换版本会 TypeLoadException）。
/// 这里改成运行时查找 + 手动挂 Harmony：
///   1. 名号标签的混合模式修正（黑色名号在 Add 混合下看不见）；
///   2. 四个模组角色在 Dread 选人界面的名号颜色（原先由 DreadNameColor override 提供）。
/// </summary>
internal static class DreadCompat
{
    internal static void Apply(Harmony harmony)
    {
        try
        {
            Type? dreadText = AccessTools.TypeByName("MegaCrit.Sts2.Core.Nodes.Screens.Dread.NDreadNameText");
            if (dreadText == null)
            {
                MainFile.Logger.Info("[StS2Mod] Dread 接口不存在（0.111），跳过恐惧模式名号补丁");
                return;
            }

            MethodInfo? setText = AccessTools.Method(dreadText, "SetNameText", new[] { typeof(LocString), typeof(Color) });
            if (setText != null)
            {
                harmony.Patch(setText, postfix: new HarmonyMethod(
                    AccessTools.Method(typeof(DreadCompat), nameof(SetNameTextPostfix))));
                MainFile.Logger.Info("[StS2Mod] 已挂 Dread 名号混合模式补丁");
            }
            else
            {
                MainFile.Logger.Warn("[StS2Mod] NDreadNameText.SetNameText(LocString, Color) 未找到");
            }

            MethodInfo? nameColor = AccessTools.PropertyGetter(typeof(CharacterModel), "DreadNameColor");
            if (nameColor != null)
            {
                harmony.Patch(nameColor, postfix: new HarmonyMethod(
                    AccessTools.Method(typeof(DreadCompat), nameof(DreadNameColorPostfix))));
                MainFile.Logger.Info("[StS2Mod] 已挂 Dread 名号颜色补丁");
            }
            else
            {
                MainFile.Logger.Info("[StS2Mod] CharacterModel.DreadNameColor 不存在（0.111），跳过名号颜色补丁");
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn("[StS2Mod] Dread 兼容补丁挂载失败: " + e.Message);
        }
    }

    /// <summary>
    /// 本体 <c>dread_name_text.tscn</c> 里 %Name 的材质是 Add（加色）混合：
    /// 黑色在加色下等于什么都不加，主标签完全不可见。接近纯黑时切成 Mix，其余颜色恢复 Add。
    /// </summary>
    private static void SetNameTextPostfix(Control __instance)
    {
        RichTextLabel? label = __instance.GetNodeOrNull<RichTextLabel>("%Name");
        if (label?.Material is not CanvasItemMaterial material) return;

        Color c = label.SelfModulate;
        bool isBlack = c.R <= 0.05f && c.G <= 0.05f && c.B <= 0.05f;
        material.BlendMode = isBlack ? CanvasItemMaterial.BlendModeEnum.Mix : CanvasItemMaterial.BlendModeEnum.Add;
    }

    /// <summary>五个模组角色在 Dread 选人界面的名号颜色（与原先 override 的取值一致）。</summary>
    private static void DreadNameColorPostfix(CharacterModel __instance, ref Color __result)
    {
        __result = __instance switch
        {
            Bard => new Color("dcd0c0c0"),
            PlagueDoctor => new Color("1dd9afc0"),
            Thief => new Color("000000ff"),
            Paladin => new Color("e8c86ac0"),
            TrainerMod.Content.Trainer => new Color("c78d5dc0"),
            Scholar => new Color("cbb3e6c0"),
            _ => __result
        };
    }
}
