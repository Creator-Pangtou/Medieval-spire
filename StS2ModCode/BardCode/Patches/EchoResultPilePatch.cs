using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 回声的「**打出后回手**」对**任何卡牌**生效（不只吟游卡）。
///
/// ## 为什么需要这条补丁
/// 回声原先只写在 <see cref="Cards.BardCard"/> 的覆写里
/// （stable：`GetResultPileTypeForCardPlay`；beta：`GetResultLocationForCardPlay`）——
/// 于是「重奏」把回声贴给**别的角色的牌**（本体牌如「至亮之焰」「啄击」，或本模组瘟疫/盗贼的牌）时，
/// **关键词加上了、却没人认它**：那张牌照旧进弃牌堆，玩家看到的就是"回声无效"
/// （2026-10-14 线上玩家报）。
///
/// 这里把同一条规则挂到**引擎方法**上：不管牌是谁家的，只要它身上有回声，就改判回手。
/// 与"费用保底"那半边的分工一致 —— 保底早在 <see cref="EchoCostFloorPatch"/> 里就是通用写法
/// （判据 <see cref="MelodyHelper.HasLocalKeyword"/>），只有"回手"这半边漏在了基类里。
///
/// ⓘ 吟游卡自己那份覆写**保留**（文档更集中）；两边结果相同，本补丁对它们是无操作
///   ——改判后的结果已经不是 Discard 了，这里直接返回。
///
/// ⚠️ 判据用 <see cref="MelodyHelper.HasLocalKeyword"/>（**本地**关键词）而不是 `HasKeyword`：
///    与费用保底、乐曲统计等处同一口径（只认本场战斗贴上的本地关键词）。
///
/// 语义与 BardCard 那份逐字一致：**只把 Discard 那一支改成 Hand**，
/// 消耗（Exhaust）与能力牌（None）保持原样。
/// </summary>
internal static class EchoResultPilePatch
{
#if BETA
    /// <summary>beta（0.111）：归位 API 返回 <c>CardLocation(player, pileType, position)</c>。</summary>
    //⚠️ 这个方法是 protected，写不了 `nameof` → 用字符串名（Harmony 按名字 + 参数类型解析目标）。
    [HarmonyPatch(typeof(CardModel), "GetResultLocationForCardPlay")]
    internal static class Beta
    {
        [HarmonyPostfix]
        private static void Postfix(CardModel __instance, ref CardLocation __result)
        {
            if (__result.pileType != PileType.Discard) return;
            if (__instance.Owner is not { } owner) return;
            if (!MelodyHelper.HasLocalKeyword(__instance, BardKeywords.Echo)) return;

            //位置与吟游卡那份覆写一致：回手放**牌堆底部**。
            __result = new CardLocation(owner, PileType.Hand, CardPilePosition.Bottom);
        }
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
