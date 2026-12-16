using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 「法术」词条的**通用拦截**——给「抄录」把法术词条挂到本体卡之后的场景兜底。
///
/// 学者自己的法术牌在 <see cref="Cards.ScholarCard.IsPlayable"/> 里已经拦过枯竭；
/// 这里在 <see cref="CardModel.CanPlay"/> 的出口再按**关键词**统一判一次：
/// 任何带法术词条的牌，只要拥有者身上枯竭 ≥ 1，一律标成 `BlockedByCardLogic`。
/// 两条路同时成立时只是重复置同一标志位，没有副作用。
/// </summary>
[HarmonyPatch]
internal static class SpellDepletionPatch
{
    /// <summary>
    /// `CanPlay` 有两个重载（无参与 out 参），`nameof` 会歧义；out 参数也写不进特性，
    /// 所以用 `TargetMethod()` 动态解析（同主模组 SoulRecallCanPlayPatch 的写法）。
    /// </summary>
    private static MethodBase TargetMethod()
        => AccessTools.Method(
            typeof(CardModel), "CanPlay",
            [typeof(UnplayableReason).MakeByRefType(), typeof(AbstractModel).MakeByRefType()]);

    [HarmonyPostfix]
    private static void BlockSpellsWhenDepleted(
        CardModel __instance, ref UnplayableReason reason, ref bool __result)
    {
        if (!SpellRules.IsSpell(__instance)) return;

        // 「无视枯竭」的牌（奥术新星）走 ScholarCard.IsPlayable 的放行口径，
        // 这里不能再一刀切（2026-11-29 作者报「有枯竭时奥术新星仍然无法使用」）。
        if (__instance is ScholarCard { IgnoresDepletion: true }) return;

        if (__instance.Owner?.Creature?.GetPower<DepletionPower>() is not { Amount: > 0 }) return;

        reason |= UnplayableReason.BlockedByCardLogic;
        __result = false;
    }
}

/// <summary>
/// hover 兜底：带法术词条的牌自动挂「枯竭」说明。
///
/// `CardModel.HoverTips` 本身会按 `Keywords` 自动挂**法术**的 hover（关键词表里有）
/// 但枯竭不是这张牌的关键词，不会自动出现；学者牌的基类自己加过一条，
/// 抄录挂上词条的本体卡没有那条路径，所以这里按关键词统一补，最后 Distinct 去重
/// （`HoverTipFactory.FromKeyword` 对同一关键词返回缓存实例，引用级去重即可）。
/// </summary>
[HarmonyPatch(typeof(CardModel), "get_HoverTips")]
internal static class SpellHoverPatch
{
    [HarmonyPostfix]
    private static void AddDepletionHover(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (!SpellRules.IsSpell(__instance)) return;

        __result = __result
            .Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)])
            .Distinct();
    }
}
