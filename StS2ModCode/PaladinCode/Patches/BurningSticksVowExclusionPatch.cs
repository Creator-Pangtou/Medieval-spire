using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 燃烧木棍（<see cref="BurningSticks"/>）排除誓言牌。
///
/// 部分誓言牌为了能进商店/卡牌奖励，内部类型是 <see cref="CardType.Skill"/>
/// （永不停歇 / 矢志不渝 / 忍受苦痛 / 找寻方向 / 所向披靡 / 坚定的信仰 等），
/// 但它们卡面写「誓言」、不可打出，设计上不是技能牌。
/// 本体燃烧木棍的判据只看 <c>card.Type == CardType.Skill</c>：
/// 这些牌被消耗（被别的效果吃掉）时会被克隆回手——玩家看到的就是「誓言牌被当成技能牌取回」。
///
/// 这里在 <c>AfterCardExhausted</c> 之前直接拦掉誓言牌（<see cref="IVowCard"/> 标记），
/// 真正的技能牌仍走原版逻辑。
/// </summary>
[HarmonyPatch(typeof(BurningSticks), nameof(BurningSticks.AfterCardExhausted))]
internal static class BurningSticksVowExclusionPatch
{
    [HarmonyPrefix]
    private static bool Prefix(CardModel card)
    {
        try
        {
            return card is not IVowCard;
        }
        catch (Exception e)
        {
            //补丁绝不能拖垮消耗流程；异常时退回原版。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 燃烧木棍誓言牌排除补丁失败: {e.Message}");
            return true;
        }
    }
}
