using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 「药水的未来」（The Future of Potions）换牌事件：把**誓言牌**从「获得技能牌」的候选里剔掉。
///
/// 事件的换牌逻辑用
/// `CardCreationOptions.ForNonCombatWithUniformOdds(角色池, c => c.Rarity == 药水稀有度 && c.Type == 随机类型)`
/// 造卡牌奖励。卡牌奖励路径（`GetPossibleCards → CardFactory.CreateForReward`）**不看
/// `CanBeGeneratedInCombat`**（那个标记只作用于战斗内随机造牌），而 5 张技能型誓言牌
/// （忍受苦痛/所向披靡=普通，永不停歇/找寻方向=罕见，矢志不渝=稀有）就在角色池里，
/// 于是会混进这个事件的技能选项；事件随后还会把奖励牌全部升级，而誓言牌
/// `MaxUpgradeLevel = 0` 升不了，观感也不一致。
///
/// 做法：在 `CardCreationOptions.GetPossibleCards` 之后过滤，但**只针对这个事件**创建的
/// options——事件传进来的 `CardPoolFilter` 是它自己的 lambda（编译产物的类型嵌套在
/// <see cref="TheFutureOfPotions"/> 里），沿 `DeclaringType` 链就能认出来；其他来源
/// （战斗奖励、商店、其他事件/遗物）一律不动。认不出来时原样返回，行为不受影响。
/// </summary>
[HarmonyPatch(typeof(CardCreationOptions), nameof(CardCreationOptions.GetPossibleCards))]
internal static class FutureOfPotionsVowFilterPatch
{
    [HarmonyPostfix]
    private static IEnumerable<CardModel> Postfix(
        IEnumerable<CardModel> __result, CardCreationOptions __instance)
    {
        try
        {
            if (!IsFromTheFutureOfPotions(__instance)) return __result;

            // 候选集本来就只有几十张，materialize 一次让过滤在 try 内完成。
            return __result.Where(c => !VowTypeLabelPatch.IsVowCard(c)).ToList();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] FutureOfPotionsVowFilterPatch failed: {e.Message}");
            return __result;
        }
    }

    /// <summary>这份 options 的候选过滤器是不是「药水的未来」里那个 lambda。</summary>
    private static bool IsFromTheFutureOfPotions(CardCreationOptions options)
    {
        MethodInfo? method = options.CardPoolFilter?.Method;
        for (Type? type = method?.DeclaringType; type != null; type = type.DeclaringType)
        {
            if (type == typeof(TheFutureOfPotions)) return true;
        }
        return false;
    }
}
