using System;
using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 能量计数器数字的描边兜底。
///
/// 颜色由角色模型的 <c>EnergyLabelOutlineColor</c> 提供（本体
/// <c>NEnergyCounter.RefreshLabel</c> 每次刷新都会套上去），但**描边宽度**是场景里的
/// 主题常量。我们自定义的 <c>energy_counter_*.tscn</c> 没带足够的 <c>outline_size</c>，
/// 光有颜色也看不出描边，所以这里按需补一个最小值。
///
/// 目前只覆盖模组里**浅色能量宝石 + 默认无描边**的两个角色：圣骑士（2026-11-09）
/// 与吟游诗人（2026-12-08）。其他角色的计数器一个都不碰，且当前值已经够大时什么都不做。
/// </summary>
[HarmonyPatch(typeof(NEnergyCounter), "_Ready")]
internal static class EnergyCounterOutlinePatch
{
    /// <summary>最小描边宽度（像素）。字体约 60px 时 8px 描边读起来最稳。</summary>
    private const int MinOutlineSize = 8;

    [HarmonyPostfix]
    private static void Postfix(NEnergyCounter __instance)
    {
        try
        {
            if (AccessTools.Field(typeof(NEnergyCounter), "_player")?.GetValue(__instance)
                is not Player player)
            {
                return;
            }

            if (player.Character is not (StS2Mod.PaladinCode.Character.Paladin
                or StS2Mod.BardCode.Character.Bard))
            {
                return;
            }

            // 用 Control 而不是具体类型取节点：MegaLabel 的基类在游戏侧，
            // 主题覆盖方法在 Control 上，这样不依赖它到底是 Label 还是 RichTextLabel。
            if (__instance.GetNodeOrNull<Control>("Label") is not { } label) return;

            if (label.GetThemeConstant("outline_size") >= MinOutlineSize) return;

            label.AddThemeConstantOverride("outline_size", MinOutlineSize);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] energy label outline failed: {e.Message}");
        }
    }
}
