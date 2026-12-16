using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Cards;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 「指挥」在场时，给**琴音**的卡面补一行「抽 X 张牌」（X = 指挥层数）。
///
/// 为什么必须补：琴音的"多抽一张"是**运行时**才有的（取决于你身上有没有指挥），
/// 而本地化文本是静态的——不补的话玩家只会看到琴音原本那句，不知道它现在还会过牌。
/// 打法与同目录的 <see cref="CardBareKeywordPatch"/> 完全一样：给描述拼装打后置补丁，
/// 描述是**所有**取描述的地方（手牌 / 牌堆 / 预览）的统一出口，打一处就全覆盖。
///
/// 同样打两个入口（卡面 + 升级预览），理由见 CardBareKeywordPatch 的类注释：
/// 那两个公开方法各自直连一个私有重载，打公开入口更省事、覆盖范围一样。
///
/// 与 CardBareKeywordPatch 不冲突：它只处理「乐曲」「回声」两个裸关键词，
/// 而琴音一个都不带，两者不会对同一张牌动手。
/// </summary>
internal static class ConductorNoteText
{
    internal static string Append(CardModel card, string description)
    {
        if (card is not LuteNote) return description;
        if (string.IsNullOrEmpty(description)) return description;

        //⚠️ 图鉴/卡牌奖励这类界面渲染的是**典范模型**（canonical）：对它取 Owner 不是"拿到 null"，
        //   而是**抛 `CanonicalModelException`**（本体 `AbstractModel.AssertMutable`）——
        //   本补丁跑在 `NCardGrid` 的建格循环里，异常会把那一格卡面的描述整段打断，
        //   卡上只剩本体兜底占位符「If you can read this, there is a bug.」
        //   （2026-10-14 由「多重抵御」的同款补丁在图鉴实机踩到，这里是同类隐患一并堵上）。
        if (card.IsCanonical) return description;

        //战斗外没有战斗状态，取不到「指挥」→ 跳过。
        if (card.Owner?.Creature.GetPower<ConductorPower>() is not { } conductor) return description;

        //⚠️ 不能缓存：本地化是注册后才可用的，每次现读。
        LocString text = new("cards", "STS2MOD-CONDUCTOR.noteDraw");
        if (!text.Exists()) return description;

        //层数 = 打出的指挥张数：只追加**一行**"抽X张牌"，别按层数追加多行。
        text.Add("Cards", conductor.Amount);
        return description + "\n" + text.GetFormattedText();
    }
}

/// <summary>卡面描述（手牌 / 牌堆 / 图鉴等所有取描述的地方）。</summary>
[HarmonyPatch(typeof(CardModel), "GetDescriptionForPile", new[] { typeof(PileType), typeof(Creature) })]
internal static class ConductorNoteTextPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
        => __result = ConductorNoteText.Append(__instance, __result);
}

/// <summary>升级预览的那份描述。</summary>
[HarmonyPatch(typeof(CardModel), "GetDescriptionForUpgradePreview")]
internal static class ConductorNoteTextUpgradePreviewPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
        => __result = ConductorNoteText.Append(__instance, __result);
}
