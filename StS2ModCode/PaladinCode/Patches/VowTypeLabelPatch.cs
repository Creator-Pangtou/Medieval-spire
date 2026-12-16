using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 把圣骑士**誓言牌**的类型字样改成「誓言」。
///
/// 现有誓言牌是本体 Quest 卡；「矢志不渝」为了能进商店/卡牌奖励而是
/// `CardType.Skill + Rare`，但同样实现 <see cref="IVowCard"/>，所以这里用标记接口判定，
/// 不再硬编码 `CardType.Quest`。
/// 卡面类型牌唯一的绘制点是 `NCard.UpdateTypePlaque()`：
/// `Model.Type.ToLocString().GetFormattedText()`。这里在它之后覆写文本，
/// 只对圣骑士两个卡池（角色池 `PaladinCardPool` / 衍生牌共享池 `PaladinVowCardPool`）
/// 里的誓言牌生效，不影响本体任务牌。
/// 文本来自 `card_keywords` 表的 `STS2MOD-VOW.title`。
/// </summary>
[HarmonyPatch(typeof(NCard), "UpdateTypePlaque")]
internal static class VowTypeLabelPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCard __instance)
    {
        try
        {
            CardModel? model = __instance.Model;
            if (model == null) return;
            if (!IsVowCard(model)) return;

            if (AccessTools.Field(typeof(NCard), "_typeLabel")?.GetValue(__instance) is not MegaLabel label)
                return;

            const string table = "card_keywords";
            const string key = "STS2MOD-VOW.title";
            string text = LocString.Exists(table, key)
                ? new LocString(table, key).GetFormattedText()
                : model.Type.ToLocString().GetFormattedText();

            label.SetTextAutoSize(text);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] VowTypeLabelPatch failed: {e.Message}");
        }
    }

    /// <summary>
    /// 这张牌是不是**卡面显示「誓言」**的誓言牌——本补丁、标题描边补丁与
    /// 百科类型筛选补丁（<see cref="VowCardLibraryFilterPatch"/>）共用同一判据。
    /// </summary>
    /// <remarks>
    /// 「IVowCard」覆盖技能/能力类型但显示誓言的牌（矢志不渝、永不停歇、忍受苦痛、
    /// 找寻方向、所向披靡）；`Type == Quest` 覆盖链式誓言牌与最终牌
    /// （神圣之躯/堕落之魂是 Power 类型 + Quest 稀有度，没实现接口）。
    /// 卡池判定必须有：只认圣骑士的两个池，绝不碰本体或其他模组的 Quest 卡。
    /// </remarks>
    internal static bool IsVowCard(CardModel model)
        => (model is IVowCard || model.Type == CardType.Quest)
           && (model.Pool is PaladinCardPool or PaladinVowCardPool);
}

/// <summary>
/// 誓言牌的**标题描边色**也按 Quest 显示。
///
/// 本体的 `NCard.UpdateTitleLabel()` → `GetTitleLabelOutlineColor()` 按 `Rarity` 取色：
/// Rare 是深金色（#6B4B00），Quest 是棕橙色（#7E3E15）。
/// 「矢志不渝」为了进商店/奖励保留 Rare，所以卡面要单独强制成 Quest 色，
/// 才能和「未竟之路」的卡面观感完全一致。
///
/// 只改卡面颜色，不动内部稀有度——奖励界面的稀有光效等仍按 Rare 走。
/// </summary>
[HarmonyPatch(typeof(NCard), "GetTitleLabelOutlineColor")]
internal static class VowTitleOutlinePatch
{
    [HarmonyPostfix]
    private static void Postfix(NCard __instance, ref Color __result)
    {
        try
        {
            CardModel? model = __instance.Model;
            if (model == null) return;
            if (!VowTypeLabelPatch.IsVowCard(model)) return;

            __result = StsColors.cardTitleOutlineQuest;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] VowTitleOutlinePatch failed: {e.Message}");
        }
    }
}
