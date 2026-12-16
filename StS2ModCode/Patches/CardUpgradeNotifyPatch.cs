using System;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Powers;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 「卡牌在战斗中被升级」的广播——引擎没有现成钩子，给 <c>CardModel.UpgradeInternal</c>
/// 挂 postfix，把事件转给升级那张牌的拥有者身上的所有 <see cref="ProgressPower"/>。
///
/// 只认**战斗内**升级：牌组/篝火/事件里的升级 `CombatState == null` 不算；
/// 升级预览克隆（`UpgradePreviewType` 是预览）也不算——否则打开牌组看升级预览就白拿格挡。
/// 升级命令本身在两端同步执行，格挡结算走 `CreatureCmd`，多人一致。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.UpgradeInternal))]
internal static class CardUpgradeNotifyPatch
{
    [HarmonyPostfix]
    private static void NotifyProgressPowers(CardModel __instance)
    {
        try
        {
            if (__instance.IsCanonical) return;
            if (__instance.UpgradePreviewType != CardUpgradePreviewType.None) return;
            //升级预览克隆**不在任何牌堆里**（`NUpgradePreview.Reload` 先 Clone+UpgradeInternal，
            //之后才把 UpgradePreviewType 设成 Combat）——只看预览类型会漏拦，悬停/预览会白送进步格挡。
            if (__instance.Pile is null) return;
            if (__instance.Owner is not { } owner) return;
            if (__instance.CombatState is null) return;
            if (owner.Creature is null) return;

            foreach (ProgressPower power in owner.Creature.GetPowerInstances<ProgressPower>().ToList())
            {
                power.NotifyCardUpgraded(__instance);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 升级广播失败: {e.Message}");
        }
    }
}
