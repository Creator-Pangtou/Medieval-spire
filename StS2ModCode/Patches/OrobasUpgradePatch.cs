using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using StS2Mod.StS2ModCode.Cards;
using StS2Mod.StS2ModCode.Relics;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 先古遗物扩展：把瘟疫医生的起始卡/起始遗物接入欧罗巴斯的两个先古遗物。
/// 欧洛巴斯之触（TouchOfOrobas）：神秘香囊 → 奇异香囊（RelicCmd.Replace 替换）。
/// 古老牙齿（ArchaicTooth）：猛毒 → 狂毒（CardCmd.Transform 变形，保留升级/附魔状态）。
/// 两个映射 getter 每次调用都会新建字典，postfix 直接向返回值补条目即可生效。
/// </summary>
[HarmonyPatch]
internal static class OrobasUpgradePatch
{
    //属性 getter 的补丁需用字符串属性名 + MethodType.Getter（nameof(get_XXX) 无法编译）。
    [HarmonyPatch(typeof(ArchaicTooth), "TranscendenceUpgrades", MethodType.Getter)]
    [HarmonyPostfix]
    private static void AddVirulentTranscendence(Dictionary<ModelId, CardModel> __result)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.PlagueDoctorEntry)) return;
        __result[ModelDb.GetId<Virulent>()] = ModelDb.Card<FrenzyVenom>();
    }

    [HarmonyPatch(typeof(TouchOfOrobas), "RefinementUpgrades", MethodType.Getter)]
    [HarmonyPostfix]
    private static void AddSecretRemedyRefinement(Dictionary<ModelId, RelicModel> __result)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.PlagueDoctorEntry)) return;
        __result[ModelDb.GetId<SecretRemedy>()] = ModelDb.Relic<RefinedRemedy>();
    }

    /// <summary>
    /// 古老牙齿的「狂毒」预览与猛毒的真实升级状态对齐。
    /// 本体对升级过的起始牌会额外 `CardCmd.Upgrade` 一次；狂毒/猛毒的映射来自模组，
    /// 若本体这条路把升级状态带错，悬停里就会固定显示「狂毒+」。
    /// 这里只在我们自己的猛毒→狂毒映射上兜底：按起始牌的实际升级状态强制对齐。
    /// </summary>
    [HarmonyPatch(typeof(ArchaicTooth), "GetTranscendenceTransformedCard", MethodType.Normal)]
    [HarmonyPostfix]
    private static void AlignFrenzyVenomUpgrade(CardModel starterCard, CardModel? __result)
    {
        if (__result == null) return;
        if (!CharacterToggles.IsEnabled(CharacterToggles.PlagueDoctorEntry)) return;
        if (starterCard.Id != ModelDb.GetId<Virulent>()) return;
        if (__result.Id != ModelDb.GetId<FrenzyVenom>()) return;

        bool wantUpgraded = starterCard.IsUpgraded;
        if (__result.IsUpgraded == wantUpgraded) return;

        if (wantUpgraded)
            CardCmd.Upgrade(__result);
        else
            CardCmd.Downgrade(__result);
    }
}
