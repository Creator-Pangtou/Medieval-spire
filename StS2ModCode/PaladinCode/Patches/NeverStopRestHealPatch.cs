using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 给「正常休息回血」打标记。
///
/// 永不停歇只在选择休息处「休息」选项时移除；但 <c>Hook.AfterRestSiteHeal</c>
/// 也会被 Mend（治疗队友）等其他休息处治疗调用，光靠 <c>isMimicked</c> 区分不了。
/// 这里在 <see cref="HealRestSiteOption.ExecuteRestSiteHeal"/> 调用链期间置位，
/// 异步任务结束时释放；永不停歇的 <c>AfterRestSiteHeal</c> 只在该标记下移除。
/// </summary>
[HarmonyPatch(typeof(HealRestSiteOption), nameof(HealRestSiteOption.ExecuteRestSiteHeal))]
internal static class NeverStopRestHealPatch
{
    [HarmonyPrefix]
    private static void Prefix(Player player, bool isMimicked)
    {
        if (!isMimicked)
            NeverStopManager.BeginNormalRestHeal(player);
    }

    [HarmonyPostfix]
    private static void Postfix(Player player, Task __result, bool isMimicked)
    {
        if (isMimicked) return;

        if (__result == null)
        {
            NeverStopManager.EndNormalRestHeal(player);
            return;
        }

        __result.ContinueWith(
            _ => NeverStopManager.EndNormalRestHeal(player),
            TaskScheduler.Default);
    }
}
