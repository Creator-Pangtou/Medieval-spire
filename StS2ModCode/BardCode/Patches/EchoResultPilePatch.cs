using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 「重奏」能给其他角色的牌添加回声。吟游牌由 BardCard 自行处理，
/// 其他牌在引擎计算出默认去向后检查本地关键词，消耗和临时复制品保持原去向。
/// </summary>
internal static class EchoResultPilePatch
{
#if BETA
    internal static CardLocation Resolve(CardModel card, CardLocation location)
    {
        if (location.pileType != PileType.Discard ||
            card.Owner is not { } owner ||
            !MelodyHelper.HasLocalKeyword(card, BardKeywords.Echo))
            return location;

        return new CardLocation(owner, PileType.Hand, CardPilePosition.Bottom);
    }

    [HarmonyPatch(typeof(CardModel), "GetResultLocationForCardPlay", new System.Type[0])]
    internal static class Beta
    {
        // Harmony 的透传后置补丁从第一个参数接收原返回值，避开 ref __result 绑定。
        // BardCard 的覆写会调用 base，跳过它可避免重复查询关键词。
        [HarmonyPostfix]
        private static CardLocation Postfix(CardLocation location, CardModel __instance)
            => __instance is Cards.BardCard ? location : Resolve(__instance, location);
    }
#else
    /// <summary>stable（0.107）：归位 API 只返回一个 <c>PileType</c>。</summary>
    //⚠️ 这个方法是 protected，写不了 `nameof` → 用字符串名（Harmony 按名字 + 参数类型解析目标）。
    [HarmonyPatch(typeof(CardModel), "GetResultPileTypeForCardPlay")]
    internal static class Stable
    {
        [HarmonyPostfix]
        private static void Postfix(CardModel __instance, ref PileType __result)
        {
            if (__result != PileType.Discard) return;
            if (!MelodyHelper.HasLocalKeyword(__instance, BardKeywords.Echo)) return;

            __result = PileType.Hand;
        }
    }
#endif
}
