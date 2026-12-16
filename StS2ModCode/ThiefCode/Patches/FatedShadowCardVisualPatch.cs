using System;
using System.Linq;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using StS2Mod.ThiefCode.Modifiers;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 给**带有「殒命暗影本质」的卡**（也就是殒命暗影变身成的那张"别人的牌"）加一层视觉标记：
/// **半透明 + 一点紫调**，并点亮引擎自带的那圈光晕（紫罗兰色）。
///
/// ## 为什么需要
/// 殒命暗影变身之后，卡面就是一张**真真正正的别的牌**（打击就该长得像打击）——
/// 没有标记的话玩家根本认不出"这张还是我那把回旋镖"。
///
/// ## 做法：复用引擎自带的两个口子，不引入任何新美术
///  · `NCard.Body.Modulate` —— 卡的可视根节点。调成半透明 + 淡紫，卡片整体就像"影子"。
///    （引擎只在 `NCard.Reset()` 里把它写回 `Colors.White`，所以不会和我们抢；
///      节点被回收复用时我们靠 `UpdateVisuals` 再刷回来。）
///  · `NCard.CardHighlight` —— 本体那圈高亮发光（`NCardHighlight`，可打出时是青、卡池稀有度是金）。
///    我们把它染成**紫罗兰**并 `AnimShow()`，于是"影子牌"有一圈和常规状态都不撞色的光边。
///
/// ## 两条纪律
///  · **只撤自己上的色**：节点上打 `Meta` 记录"这层影是我们上的"，只在标记还在时才还原
///    （否则会把引擎自己因为"可打出"而点亮的高亮给按掉 ✗）；
///  · **整段 try/catch**：这是 UI 补丁，绝不能让异常冒到渲染流程里去
///    （参见 [[sts2mod-harmony-async-prefix]] 的教训：补丁抛异常会连坐）。
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
internal static class FatedShadowCardVisualPatch
{
    /// <summary>节点标记：这张卡节点当前是否被我们"上过影"。只用于撤销，不做判断依据。</summary>
    private static readonly StringName ShadowMeta = new("sts2mod_fated_shadow");

    /// <summary>半透明 + 一点紫——"影子"的观感。alpha 别压太低，否则卡面文字看不清。</summary>
    private static readonly Color ShadowTint = new(0.88f, 0.84f, 1f, 0.80f);

    /// <summary>
    /// 光晕色：**黑**（2026-10-06 用户指定，先用紫罗兰但实测引擎会把它收掉、且用户更喜欢黑）。
    /// 引擎自带三种是 可打出青 / 稀有金 / 危险红，黑不属于任何一种，天然区分得开。
    /// 想调成"暗紫"之类只需改这一个常量。
    /// </summary>
    private static readonly Color ShadowGlow = Colors.Black;

    /// <summary>
    /// 光晕的"宽度"——`NCardHighlight` 的发光就是 shader 里一个叫 `width` 的参数，
    /// `AnimShow()` 把它补间到 <b>0.075</b>、`AnimHide()`/`AnimHideInstantly()` 补间/直接归 0。
    /// 我们**直接写这个值**（不走补间），见下面为什么不调 AnimShow。
    /// </summary>
    private const float GlowWidth = 0.075f;

    [HarmonyPostfix]
    private static void ApplyShadowLook(NCard __instance)
    {
        try
        {
            NCardHighlight highlight = __instance.CardHighlight;
            bool isShadow = HasEssence(__instance.Model);

            if (isShadow)
            {
                __instance.Body.Modulate = ShadowTint;
                highlight.Modulate = ShadowGlow;

                //⚠️ **直接写 shader 的 width，不要调 `AnimShow()`**（2026-10-06 实机踩过）：
                //   引擎"关掉高亮"走的是 `AnimHideInstantly()` → **只把 width 归 0，`Visible` 一直是 true**。
                //   所以"看不见才重放 AnimShow"这种守卫永远不触发（第一次被引擎收掉后就再也不亮）。
                //   而且 `AnimShow` 是 0.5 秒补间，每次刷新都调会不停重启补间、永远爬不到 0.075。
                //   直接赋常量值：刷新多少次都稳稳停在那里。
                highlight.SetShaderParameter(GlowWidth);

                __instance.SetMeta(ShadowMeta, true);
            }
            else if (__instance.HasMeta(ShadowMeta))
            {
                //还原成引擎的默认样子（只撤自己上的那层，见类注释第一条纪律）。
                __instance.Body.Modulate = Colors.White;
                highlight.Modulate = NCardHighlight.playableColor;
                highlight.SetShaderParameter(0f);
                __instance.RemoveMeta(ShadowMeta);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 殒命暗影卡面标记绘制失败（本张跳过）: {e.Message}");
        }
    }

    /// <summary>
    /// 这张卡带不带"殒命暗影的本质"。
    /// ⚠️ `CardModifier.Modifiers` 对**没有任何挂件的卡**返回空集合而不是抛异常
    /// （BaseLib 底下用的是 `NotNullSpireField`，取不到就现造一个空 list），所以这里可以直接问。
    /// </summary>
    private static bool HasEssence(CardModel? card)
        => card is not null && CardModifier.Modifiers(card).Any(modifier => modifier is FatedShadowEssence);
}
