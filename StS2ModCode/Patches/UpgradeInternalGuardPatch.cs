using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// `CardModel.UpgradeInternal` 的**满级保护**：已到 `MaxUpgradeLevel` 的牌直接跳过。
///
/// 为什么要加：本体 `NUpgradePreview.Reload()`（升级预览面板）会给选中的牌做一份克隆，
/// 然后**无条件** `UpgradeInternal()` 生成"升级后"的对比卡。门道允许选择**已满级**的手牌
/// （只给保留、不升级），进入升级预览模式时，这份克隆会被叠到 2 级 —— 预览面板显示
/// 越级数值（错误）。加了这道闸后，满级牌在预览里就是"升级前后一模一样"（没有绿字）。
///
/// ⚠️ **可多次升级的牌（魔法匕首 `MaxUpgradeLevel = 999`）不受此闸影响**：它本来就可以
/// 继续升级，书签/门道选中它会再升一级，预览显示下一级（如 +2）是**正常**的
/// （作者 2026-11-30 确认）。
///
/// 对真实升级没有影响：所有会真正升级的入口（`CardCmd.Upgrade` 及各预览调用点）都已经
/// 先判 `IsUpgradable`；这里只是把"不该升级的也调 UpgradeInternal"的预览路径兜住。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.UpgradeInternal))]
internal static class UpgradeInternalGuardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(CardModel __instance)
        => __instance.IsUpgradable;
}
