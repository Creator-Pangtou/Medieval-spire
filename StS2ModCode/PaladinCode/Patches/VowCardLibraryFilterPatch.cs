using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 百科（卡牌库）的**类型筛选**把誓言牌统一收进「其他」分类。
///
/// 本体 <c>NCardLibrary</c> 的类型筛选是四个硬编码谓词：
/// `Type == Attack / Skill / Power` 与「其余」——它只看 <see cref="CardModel.Type"/>。
/// 圣骑士的誓言牌为了能正常进商店/卡牌奖励，内部类型仍是 Skill/Power
/// （例如「矢志不渝」「忍受苦痛」「找寻方向」「所向披靡」「永不停歇」是 Skill，
/// 「神圣之躯」「堕落之魂」是 Power），只在卡面把类型字样显示成「誓言」
/// （<see cref="VowTypeLabelPatch"/>）。于是百科里勾「技能牌」会把一摞誓言牌混进来，
/// 而「未竟之路」因为真实类型是 Quest 落在「其他」——两头不一致。
///
/// 这里在 `NCardLibrary._Ready` 之后把四个谓词换成与卡面一致的判定：
/// 显示「誓言」的牌（<see cref="VowTypeLabelPatch.IsVowCard"/>）一律只归入「其他」，
/// 不再出现在攻击/技能/能力栏。
///
/// 只改**百科筛选**，不动卡牌本身的 <c>Type</c>/<c>Rarity</c>——奖励池、商店、
/// 战斗内行为全部照旧。谓词替换在 `_cardTypeFilters` 字典里原地生效，
/// `UpdateFilter` 每次遍历时读取的就是新谓词。
/// </summary>
[HarmonyPatch(typeof(NCardLibrary), "_Ready")]
internal static class VowCardLibraryFilterPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCardLibrary __instance)
    {
        try
        {
            if (AccessTools.Field(typeof(NCardLibrary), "_cardTypeFilters")?.GetValue(__instance)
                is not Dictionary<NCardTypeTickbox, Func<CardModel, bool>> filters)
            {
                return;
            }

            if (GetTickbox(__instance, "_attackFilter") is not { } attack
                || GetTickbox(__instance, "_skillFilter") is not { } skill
                || GetTickbox(__instance, "_powerFilter") is not { } power
                || GetTickbox(__instance, "_otherTypeFilter") is not { } other)
            {
                return;
            }

            // 键在 _Ready 里已由本体 Add 过；这里只替换谓词。
            filters[attack] = c => c.Type == CardType.Attack && !VowTypeLabelPatch.IsVowCard(c);
            filters[skill] = c => c.Type == CardType.Skill && !VowTypeLabelPatch.IsVowCard(c);
            filters[power] = c => c.Type == CardType.Power && !VowTypeLabelPatch.IsVowCard(c);
            filters[other] = c =>
                (c.Type != CardType.Attack && c.Type != CardType.Skill && c.Type != CardType.Power)
                || VowTypeLabelPatch.IsVowCard(c);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] VowCardLibraryFilterPatch failed: {e.Message}");
        }
    }

    private static NCardTypeTickbox? GetTickbox(NCardLibrary library, string fieldName)
        => AccessTools.Field(typeof(NCardLibrary), fieldName)?.GetValue(library) as NCardTypeTickbox;
}
