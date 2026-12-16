using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers.Models;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 蛋类遗物（熔火之蛋 / 寒冰之蛋 / 剧毒之蛋）的"获得时升级"**每张牌只升一次**。
///
/// 原版 <c>EggRelicHelper.UpgradeValidCards</c> 的判据只有 <c>card.IsUpgradable</c>：
/// 本体卡满级即不可升，重复调用自然无害；但本模组的魔法匕首 <c>MaxUpgradeLevel = 999</c>，
/// 永远 <c>IsUpgradable</c>。而商店的 <c>MerchantEntry.OnMerchantInventoryUpdated()</c>
/// 在**任何一次购买之后**（新增/删牌/买卡）都会重新走 `Hook.ModifyMerchantCardCreationResults`，
/// 于是挂着熔火之蛋时，商品里的魔法匕首每刷新一次就再 +1——2026-12-09 玩家反馈：
/// 在商店看到 +1，删完牌后变成 +2（多人局里队友购买也会触发同一条刷新）。
///
/// 修法：整段接管该 helper，只在 <c>CurrentUpgradeLevel == 0</c> 时升级。
/// 这与原版 <c>MoltenEgg.TryModifyCardBeingAddedToDeck</c> 自己"已升级就不再升"的判据一致；
/// 对本体卡（<c>MaxUpgradeLevel = 1</c>，升过即 IsUpgradable=false）行为完全等价。
///
/// ⚠️ 三级蛋的 <c>ModifyMerchantCardCreationResults</c> / <c>TryModifyCardRewardOptionsLate</c>
/// 都汇到这一个 helper，所以只挂这一处即可。
/// </summary>
[HarmonyPatch(typeof(EggRelicHelper), nameof(EggRelicHelper.UpgradeValidCards))]
internal static class EggRelicMultiUpgradeGuardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(List<CardCreationResult> cards, CardType cardType, RelicModel eggRelic)
    {
        try
        {
            foreach (CardCreationResult result in cards)
            {
                CardModel card = result.Card;
                if (card.Type != cardType) continue;
                if (!card.IsUpgradable) continue;

                // 已经享受过一次蛋的升级（或本来就被升级过）：不再叠加。
                // 原版商店 UpdateEntry 会反复调用这里，多级升级卡（魔法匕首）必须在这里挡住。
                if (card.CurrentUpgradeLevel >= 1) continue;

                CardModel upgraded = eggRelic.Owner.RunState.CloneCard(card);
                CardCmd.Upgrade(upgraded);
                result.ModifyCard(upgraded, eggRelic);
            }
        }
        catch (Exception e)
        {
            // 接管失败绝不外抛：最坏情况是这次没有享受到蛋的升级，但不能影响商店/奖励流程。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] EggRelicHelper.UpgradeValidCards 接管失败（本次跳过蛋升级）: {e}");
        }

        return false;
    }
}
