using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环牌堆里的卡面数值实时化。
///
/// 本体 <c>CardModel.UpdateDynamicVarPreview</c> 只在牌位于 Hand / Play 时运行全局钩子
/// （<c>runGlobalHooks</c> 的判据是 `Pile is Hand or Play`）。光环堆是自定义牌堆，于是
/// 卡面 `{Damage:diff()}` / `{Block:diff()}` 只显示 BaseValue——玩家看不到力量、荣耀、
/// 敏捷、附魔加成后的真实数值，而实际触发时 <see cref="PaladinAuraCard.DealAuraDamage"/> /
/// `GainAuraBlock` 是按结算时的战斗状态实算的。
///
/// 这里对**光环堆里的牌**强制按 `runGlobalHooks: true` 重算，口径与触发时一致
/// （目标传 null，所以不含易伤这种"看目标"的修正——与手牌里的普通卡面一致）。
/// 纯预览：只改 PreviewValue/EnchantedValue，不碰任何战斗状态，联机无影响。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.UpdateDynamicVarPreview))]
internal static class AuraPilePreviewPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        CardModel __instance, CardPreviewMode previewMode, Creature? target, DynamicVarSet dynamicVarSet)
    {
        try
        {
            if (__instance.CombatState == null) return true;
            if (__instance.Pile?.Type != AuraPile.Aura) return true;

            foreach (DynamicVar dynVar in dynamicVarSet.Values)
            {
                dynVar.UpdateCardPreview(__instance, previewMode, target, runGlobalHooks: true);
            }

            return false;
        }
        catch (Exception e)
        {
            // UI 路径：任何异常都不能打断卡面渲染，退回本体默认算法。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] aura pile preview failed for {__instance.Id.Entry}: {e.Message}");
            return true;
        }
    }
}
