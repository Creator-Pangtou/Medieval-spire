using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 把"某张牌的费用变了"这件事周知给场上的「鼓点」（<see cref="Beat"/>）。
///
/// ⚠️ **这里有个坑，第一版就踩了**：<c>CardModel.EnergyCostChanged</c> 这个事件**几乎不会发**。
/// <c>CardEnergyCost</c> 里真正改费的那几个方法——
/// <c>SetThisCombat</c> / <c>AddThisCombat</c> / <c>AddThisTurn</c> /
/// <c>AddUntilPlayed</c> / <c>AddThisTurnOrUntilPlayed</c>——**只往 _localModifiers 里塞一条就完事，
/// 完全不发事件**。会发事件的只有降级（ResetForDowngrade）、SetCustomBaseCost，
/// 以及回合结束清理时**由调用方**补发的那一次。
/// 所以只挂 InvokeEnergyCostChanged 的话，变调/拨弦/舞步/桥段/摇篮曲/强音改费时鼓点毫无反应——
/// 表现就是"舞步跟 6 费鼓点换完费，鼓点停在 1 费而不是 0 费"。
///
/// 因此这里挂**两处**：
///  1. 五个改费入口各挂一对 prefix/postfix，用 __state 比对前后"真实耗能"，
///     **真的变了才算一次**（否则 AddThisCombat(0) 这种空调用也会被计上）；
///  2. 基础费用的变化（升级/降级/SetCustomBaseCost）走 <c>InvokeEnergyCostChanged</c>，单独挂一个后置。
///
/// 递归安全：鼓点自己减费时也会进 <see cref="BeatNotifier.Notify"/>，
/// 但**开头就把"变化者是不是鼓点"挡掉了**——设计稿写的是"非鼓点牌耗能变化时"，
/// 鼓点的费用变化本就不该再触发一次。没了这道闸，两个鼓点会互相无限触发。
/// </summary>
[HarmonyPatch]
internal static class BeatCostChangePatch
{
    /// <summary>会改变"真实耗能"的五个入口。少一个就会漏掉对应的减费手段。</summary>
    private static readonly string[] CostMutators =
    [
        "SetThisCombat",
        "AddThisCombat",
        "AddThisTurn",
        "AddUntilPlayed",
        "AddThisTurnOrUntilPlayed",
    ];

    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (string name in CostMutators)
        {
            if (AccessTools.Method(typeof(CardEnergyCost), name) is { } method)
            {
                yield return method;
            }
        }
    }

    private static void Prefix(CardEnergyCost __instance, out int __state)
        => __state = __instance.GetWithModifiers(CostModifiers.Local);

    private static void Postfix(CardEnergyCost __instance, int __state)
    {
        //前后一致 = 这次调用什么也没改，不算一次"耗能变化"。
        if (__instance.GetWithModifiers(CostModifiers.Local) == __state) return;

        BeatNotifier.Notify(__instance._card);
    }
}

/// <summary>
/// 基础费用的变化（升级 / 降级 / <c>SetCustomBaseCost</c>）走这条路——它们会主动发事件。
/// </summary>
[HarmonyPatch(typeof(CardModel), "InvokeEnergyCostChanged")]
internal static class BeatBaseCostChangePatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance)
    {
        //⚠️ 只认**真正在牌堆里**的牌（手牌/抽牌/弃牌/消耗/出牌堆，或牌组）。
        //  升级预览/卡牌网格（NGridCardHolder.UpdateCardModel、NUpgradePreview）会在**本地**
        //  `MutableClone()` 一张牌再 `UpgradeInternal()`；克隆不在任何牌堆里，但 `Owner` 仍指向玩家、
        //  且升级若走 `EnergyCost.UpgradeBy()` 就会触发 `InvokeEnergyCostChanged`。
        //  不放这道闸的话：打开选牌/牌库的那一端会**单方面**给场上的鼓点减费，另一端不知道
        //  → 下一次校验和就是鼓点 `EnergyCost` 差 1（2026-11-20 双盗贼联机实测分叉）。
        //  `CardModel.Pile` 是按 `owner.Piles` 里 `Cards.Contains(this)` 现算的，克隆天然为 null。
        if (__instance.Pile is null) return;
        BeatNotifier.Notify(__instance);
    }
}

/// <summary>两处补丁共用的广播逻辑。</summary>
internal static class BeatNotifier
{
    /// <summary>
    /// 通知该牌主人场上的每一张鼓点。**变化者本身是鼓点就直接返回**——
    /// 设计稿写的是"非鼓点牌耗能变化时"，这一句同时挡住了递归（鼓点自己的改费不再往下传）。
    /// </summary>
    public static void Notify(CardModel changed)
    {
        if (changed is Beat) return;
        if (changed.Owner is not { } owner) return;
        if (owner.Creature.CombatState is null) return;

        foreach (CardModel card in CardPile.GetCards(
                     owner, PileType.Hand, PileType.Draw, PileType.Discard, PileType.Exhaust))
        {
            if (card is Beat beat)
            {
                beat.OnOtherCardCostChanged();
            }
        }
    }
}
