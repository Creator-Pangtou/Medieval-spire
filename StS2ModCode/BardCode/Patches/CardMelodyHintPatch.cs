using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 卡面上的旋律提示，**分两个补丁点**（因为它们依赖的节点生命周期不同）：
///
///  1. **边框色**（升调橙 / 降调蓝）挂在 <c>NHandCardHolder.UpdateCard</c> 末尾。
///     它不是自己画的，而是"借用游戏的金色高亮机制再把颜色换掉"——那段高亮逻辑
///     只存在于手牌 holder 里（游戏只有金/红两个内置色，够不着橙/蓝/紫）。
///     该方法也是手牌刷新的统一出口（能量变化经 CombatStateTracker → NPlayerHand 走到这里），
///     所以条件成立/失效能实时反映。
///
///  2. **落幕紫环**挂在 <c>NCard.UpdateVisuals</c>。紫环是挂在 <c>NCard</c> 节点上的子节点，
///     而 <c>NCard</c> 被**所有视图共用**（手牌 / 卡牌网格 / 奖励卡包 / 卡组查看），
///     这些视图全都会经过 <c>UpdateVisuals</c>。
///
///     ⚠️ 早期版本只在手牌路径里更新紫环可见性，结果卡牌节点被复用去**卡牌奖励界面**时，
///     紫环会以"离开手牌时"的状态残留显示（玩家反馈的 bug：奖励界面出现落幕提示）。
///
/// 紫环额外门控 <c>pileType == PileType.Hand</c>：
///   手牌 holder 传 Hand；卡牌奖励 / 选牌网格传 None；卡组查看传 Deck 或真实堆类型。
///   所以这一条正好等价于"这张牌此刻在你手里"。
/// </summary>
[HarmonyPatch(typeof(NHandCardHolder), nameof(NHandCardHolder.UpdateCard))]
internal static class CardMelodyBorderPatch
{
    [HarmonyPostfix]
    private static void Postfix(NHandCardHolder __instance)
    {
        if (__instance?.CardNode is not { } cardNode) return;
        if (cardNode.Model is not BardCard bard) return;

        ApplyBorderColor(cardNode, bard);
    }

    /// <summary>把借来的金色高亮换成升调橙 / 降调蓝。</summary>
    private static void ApplyBorderColor(NCard cardNode, BardCard bard)
    {
        if (bard.MelodyBorderColor is not { } color) return;

        //与原版一致：不可打出的牌不点亮（原版 ShowGlow 也要 CanPlay 且处于出牌阶段）。
        if (cardNode.Model is not { } model || !model.CanPlay()) return;

        cardNode.CardHighlight.Modulate = color;
    }
}

/// <summary>
/// 落幕紫环：挂在 <c>NCard.UpdateVisuals</c> 上（覆盖所有视图），并门控"必须处于手牌"。
/// 详见 <see cref="CardMelodyBorderPatch"/> 的类注释。
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
internal static class CardFinaleRingPatch
{
    /// <summary>落幕紫框节点的名字（挂在 %EnergyIcon 下）。</summary>
    private const string FinaleRingName = "BardFinaleRing";

    [HarmonyPostfix]
    private static void Postfix(NCard __instance, PileType pileType)
    {
        if (__instance is null) return;

        //非手牌场景（卡牌奖励 / 选牌网格传 None，卡组查看传 Deck…）一律隐藏——
        //节点会被跨视图复用，不在这里主动关掉就会残留上一次的状态。
        if (pileType != PileType.Hand || __instance.Model is not BardCard bard)
        {
            HideRing(__instance);
            return;
        }

        ApplyFinaleRing(__instance, bard);
    }

    /// <summary>隐藏紫环（不存在就什么都不做）。</summary>
    private static void HideRing(NCard cardNode)
    {
        if (FindRing(cardNode) is { } ring) ring.Visible = false;
    }

    /// <summary>落幕就绪时在能量图标处显示/隐藏紫色描边。</summary>
    private static void ApplyFinaleRing(NCard cardNode, BardCard bard)
    {
        ColorRect? ring = FindRing(cardNode);

        bool ready = bard.FinaleReady && cardNode.Model is { } model && model.CanPlay();
        if (!ready)
        {
            if (ring is not null) ring.Visible = false;
            return;
        }

        //能量图标是 NCard 场景里的 %EnergyIcon（TextureRect）。找不到就静默跳过，
        //提示只是锦上添花，不该因为拿不到节点而出问题。
        if (cardNode.GetNodeOrNull<Control>("%EnergyIcon") is not { } energyIcon) return;

        ring ??= FinaleCrystal.Create(energyIcon, FinaleRingName, BardCard.FinaleBorderColor);
        ring.Visible = true;
    }

    private static ColorRect? FindRing(NCard cardNode) =>
        cardNode.GetNodeOrNull<ColorRect>($"%EnergyIcon/{FinaleRingName}");
}
