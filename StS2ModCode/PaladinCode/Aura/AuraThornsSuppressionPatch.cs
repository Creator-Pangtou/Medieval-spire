using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 文档规则：**光环堆触发**的伤害不触发「受到攻击时」的敌方反应——
/// 荆棘（<see cref="ThornsPower"/>）与人体蜂房（<see cref="PersonalHivePower"/>）。
/// 打出那一次走正常出牌流程，两者都照常触发（2026-11-12 / 2026-11-20 作者口径）。
///
/// 光环触发伤害用 `ValueProp.Move` 正常结算（为了吃易伤/威严），这会让这些 power
/// 的 `IsPoweredAttack()` 判据成立，所以在光环触发伤害结算期间
/// （<see cref="PaladinAuraCard.AuraDamageDepth"/> &gt; 0）跳过。
/// 只影响光环触发的那一下，不改变它们对其他来源伤害的反应。
/// </summary>
[HarmonyPatch(typeof(ThornsPower), "BeforeDamageReceived")]
internal static class AuraThornsSuppressionPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ref Task __result)
    {
        if (PaladinAuraCard.AuraDamageDepth <= 0) return true;

        // async 方法被 prefix 跳过时必须补 CompletedTask，否则 await 空引用。
        __result = Task.CompletedTask;
        return false;
    }
}

/// <summary>
/// 人体蜂房（Personal Hive）：本来是「被攻击命中时往攻击者抽牌堆塞眩晕」。
/// 与荆棘同一口径——光环堆触发的伤害不是攻击命中，跳过；手动打出的那一下正常触发。
/// </summary>
[HarmonyPatch(typeof(PersonalHivePower), nameof(PersonalHivePower.AfterDamageReceived))]
internal static class AuraPersonalHiveSuppressionPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ref Task __result)
    {
        if (PaladinAuraCard.AuraDamageDepth <= 0) return true;

        __result = Task.CompletedTask;
        return false;
    }
}
