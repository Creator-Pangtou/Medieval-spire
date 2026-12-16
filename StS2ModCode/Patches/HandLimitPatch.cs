using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;

namespace StS2Mod.ScholarCode.Patches;

// 手牌上限 +N 的生效方式见 HandLimitPower（实现 BaseLib 的 IMaxHandSizeModifier）。
// 2026-11-24：**删掉了给 CardPile.MaxCardsInHand 加 postfix 的旧做法**——
// RitsuLib 会把 CardPileCmd.DrawInternal 等处对 getter 的调用整段重写成
// MaxHandSizeCalculator.Calculate(player)，getter 补丁直接失效，表现为"满腹经纶后仍然只抽到 10 张"。
// 本文件只保留手牌 >10 时的排布补丁。

/// <summary>
/// 手牌 >10 时的**扇形排布**。本体的 `HandPosHelper` 只有 1~10 张的位置/角度表，
/// `GetPosition`/`GetAngle` 在 `handSize > 10` 时**直接抛异常**（`GetScale` 只补到 12）。
///
/// 这里按 10 张那张表的几何外推：横向张角沿用 ±610px，纵向沿用 -50 + 88·t² 的弧线，
/// 角度沿用 ±15°；13 张以上再按每张 -0.03 缩小。≤10 张时**完全放行原实现**，不改变原版手感。
/// </summary>
internal static class ScholarHandLayout
{
    public static Vector2 Position(int handSize, int cardIndex)
    {
        float t = Offset(handSize, cardIndex);
        return new Vector2(610f * t, -50f + 88f * t * t);
    }

    public static float Angle(int handSize, int cardIndex)
        => 15f * Offset(handSize, cardIndex);

    public static float Scale(int handSize)
        => Math.Max(0.6f, 0.75f - 0.03f * (handSize - 12));

    /// <summary>把第 i 张映射到 [-1, 1]（左右端点），奇数张时正中那张为 0。</summary>
    private static float Offset(int handSize, int cardIndex)
    {
        float half = (handSize - 1) / 2f;
        return half <= 0f ? 0f : (cardIndex - half) / half;
    }
}

[HarmonyPatch(typeof(HandPosHelper), nameof(HandPosHelper.GetPosition))]
internal static class HandPositionExtraPatch
{
    [HarmonyPrefix]
    private static bool Prefix(int handSize, int cardIndex, ref Vector2 __result)
    {
        if (handSize <= 10) return true;
        __result = ScholarHandLayout.Position(handSize, cardIndex);
        return false;
    }
}

[HarmonyPatch(typeof(HandPosHelper), nameof(HandPosHelper.GetAngle))]
internal static class HandAngleExtraPatch
{
    [HarmonyPrefix]
    private static bool Prefix(int handSize, int cardIndex, ref float __result)
    {
        if (handSize <= 10) return true;
        __result = ScholarHandLayout.Angle(handSize, cardIndex);
        return false;
    }
}

[HarmonyPatch(typeof(HandPosHelper), nameof(HandPosHelper.GetScale))]
internal static class HandScaleExtraPatch
{
    [HarmonyPrefix]
    private static bool Prefix(int handSize, ref Vector2 __result)
    {
        if (handSize <= 12) return true;
        __result = Vector2.One * 0.8f * ScholarHandLayout.Scale(handSize);
        return false;
    }
}
