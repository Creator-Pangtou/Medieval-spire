using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 「人工制品（Artifact）」不该拦荣耀 —— 荣耀是资源，负值只是它的另一半。
///
/// 引擎的 <see cref="ArtifactPower"/> 用 `GetTypeForAmount(amount) == Debuff` 决定要不要吞掉一次状态变化，
/// 而 `Counter + AllowNegative` 的**负数一律被判成 Debuff**（那条规则是给负数力量/敏捷准备的）。
/// 荣耀恰好也是 Counter+AllowNegative → 玩家身上有人工制品时，任何"失去荣耀"都会被吞掉，
/// 还白白消耗一层人工制品（例如打出「动摇·失去」却一点荣耀都不掉）。
///
/// 本模组自己的减益判定已经在 <c>PowerExtensions.IsResourcePower</c> 里摘掉了荣耀，
/// 但 Artifact 是引擎代码、走的是硬规则 —— 所以在这里补一刀：目标 power 是荣耀时，
/// 恢复原增量并返回"未拦截"（人工制品不消耗）。
///
/// 顺带：这也是目前引擎侧唯一会"零化"负面状态的地方，其他按减益判定的通用效果
/// （图标配色等）不影响结算，暂不处理。
/// </summary>
[HarmonyPatch(typeof(ArtifactPower), nameof(ArtifactPower.TryModifyPowerAmountReceived))]
internal static class GloryArtifactPatch
{
    [HarmonyPostfix]
    private static void Postfix(PowerModel canonicalPower, decimal amount, ref bool __result, ref decimal modifiedAmount)
    {
        if (canonicalPower is not GloryPower) return;
        __result = false;
        modifiedAmount = amount;
    }
}
