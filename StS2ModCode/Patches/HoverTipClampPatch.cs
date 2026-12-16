using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// **把 hover 提示列钳进视口**——修"提示太多时整列被挤出屏幕左边、标题都看不见"。
///
/// 背景：本体 `NHoverTipSet.SetAlignment` 末尾会调 `CorrectHorizontalOverflow()`，
/// 但那段逻辑只处理"卡片提示容器 vs 文字提示容器"的相互错位，**没有兜住整列跑出屏幕**的情况；
/// 而且它在 `SetAlignment` 当下就算，此时标签还没完成一次布局，尺寸可能偏小。
/// 学者的大图书馆一张牌挂了 8 条 hover（固有/保留/法术/消耗 + 枯竭/智慧/易伤/虚弱），
/// 全屏预览里就会看到左边那一列被切掉。
///
/// 做法：`SetAlignment` 之后**延后一帧**（布局尺寸已定），把两个提示容器分别钳进视口
/// （留 8px 边距）。只在实际越界时移动，其余情况完全不动，所以不影响正常界面的手感。
/// </summary>
// ⚠️ 必须显式给参数类型：0.113 里 SetAlignment 有重载，只写 nameof 会
// "Ambiguous match found" → 整个补丁类挂载失败（0.107 反编译里只有一个重载，看不出这个坑）。
[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.SetAlignment),
    new[] { typeof(Control), typeof(HoverTipAlignment) })]
internal static class HoverTipClampPatch
{
    private const float Margin = 8f;

    private static readonly System.Reflection.FieldInfo? TextContainerField =
        AccessTools.Field(typeof(NHoverTipSet), "_textHoverTipContainer");

    private static readonly System.Reflection.FieldInfo? CardContainerField =
        AccessTools.Field(typeof(NHoverTipSet), "_cardHoverTipContainer");

    [HarmonyPostfix]
    private static void ScheduleClamp(NHoverTipSet __instance)
    {
        if (!GodotObject.IsInstanceValid(__instance)) return;

        Callable.From(() => Clamp(__instance)).CallDeferred();
    }

    private static void Clamp(NHoverTipSet set)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(set) || !set.IsInsideTree()) return;

            if (TextContainerField?.GetValue(set) is Control text) ClampControl(text);
            if (CardContainerField?.GetValue(set) is Control cards) ClampControl(cards);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] hover tip clamp failed: {e.Message}");
        }
    }

    private static void ClampControl(Control control)
    {
        if (!GodotObject.IsInstanceValid(control)) return;

        Vector2 viewport = control.GetViewportRect().Size;
        Vector2 position = control.GlobalPosition;
        Vector2 size = control.Size;

        float maxX = Math.Max(Margin, viewport.X - size.X - Margin);
        float maxY = Math.Max(Margin, viewport.Y - size.Y - Margin);

        float x = Math.Clamp(position.X, Margin, maxX);
        float y = Math.Clamp(position.Y, Margin, maxY);

        if (Math.Abs(x - position.X) > 0.5f || Math.Abs(y - position.Y) > 0.5f)
        {
            control.GlobalPosition = new Vector2(x, y);
        }
    }
}
