using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 把**运行时才获得**的「乐曲」「回声」补进卡面描述。
///
/// 问题：游戏只会自动追加它内置的那几个关键词（固有/保留/消耗…，走写死的
/// <c>CardKeywordOrder</c>），自定义关键词不在其中，所以我们的关键词一直是**手写在
/// 本地化文本里**的。可是手写的是静态文本——当「创作」把乐曲贴给一张牌、
/// 或「重奏」把回声贴给一张牌时，那张牌的描述不会变：玩家只看到 hover 里有关键词、
/// 卡面上却什么都不写，而效果其实已经生效了。
///
/// 修法：在描述拼装完成后补一道——凡是这张牌**当前确实拥有**的这两个"裸关键词"，
/// 就把引擎自己的短文本格式（`[gold]标题[/gold]` + 句点，即 <c>GetCardText()</c>）
/// 插到描述最前面。插最前是照设计稿的排版惯例：这两个关键词没有本牌专属效果文本，
/// 单独占一行排在最前（和内置的「固有」同一个位置），并且乐曲在回声之上。
///
/// ⚠️ **只处理乐曲与回声，不能把升调/降调/落幕也放进来**：
/// 那三个是"关键词：本牌专属效果"的内联写法（如「升调：造成5点伤害」），
/// 关键词与效果必须相邻；抽出来单独排最前会把语义拆散、还变成两处重复。
///
/// ⚠️ 描述里**已经手写过**该关键词时跳过（`Contains(标题)`）。本模组的乐曲牌/回声牌
/// 都是手写的（如桥段的「[gold]乐曲[/gold]。\n[gold]回声[/gold]。\n…」），
/// 不跳过就会显示两遍。
///
/// 为什么打两个方法：卡面走 <c>GetDescriptionForPile(PileType, Creature?)</c>、
/// 升级预览走 <c>GetDescriptionForUpgradePreview()</c>，两者各自直连一个**私有**重载
/// （`(PileType, DescriptionPreviewType, Creature?)`，其中 DescriptionPreviewType 是
/// CardModel 的私有嵌套枚举）。打那个私有重载只需一处，但要引用私有嵌套类型；
/// 打这两个公开入口更省事，覆盖范围一样。
/// </summary>
internal static class CardBareKeywordDescriber
{
    /// <summary>给一段已拼好的描述补上"裸关键词"行。</summary>
    internal static string Decorate(CardModel card, string description)
    {
        if (card is null || string.IsNullOrEmpty(description)) return description;

        //⚠️ 不能缓存这两个关键词到静态字段：它们的值是 BaseLib 注册时才赋的，
        //静态初始化可能跑在注册之前，那样拿到的会是默认值。每次现读。
        //⚠️ 倒序遍历：每次都是"插到最前"，所以后处理的排在更上面——乐曲在回声之上。
        CardKeyword[] bareKeywords = [BardKeywords.Echo, BardKeywords.Melody];

        //运行时关键词（含 AddKeyword 贴上的，也含全局来源）。
        IReadOnlySet<CardKeyword> keywords = card.Keywords;

        //描述以 '#' 开头（本模组的本地化都写了这个标记），补的内容要插在它后面。
        string marker = description.StartsWith("#") ? "#" : string.Empty;
        string body = description[marker.Length..];

        foreach (CardKeyword keyword in bareKeywords)
        {
            if (!keywords.Contains(keyword)) continue;

            string title = keyword.GetTitle().GetFormattedText();
            if (string.IsNullOrEmpty(title)) continue;

            //已经手写过就不重复补（避免出现两遍"乐曲。"）。
            if (body.Contains(title)) continue;

            body = keyword.GetCardText() + "\n" + body;
        }

        return marker + body;
    }
}

/// <summary>卡面描述（手牌 / 牌堆 / 图鉴等所有取描述的地方）。</summary>
[HarmonyPatch(typeof(CardModel), "GetDescriptionForPile", new[] { typeof(PileType), typeof(Creature) })]
internal static class CardBareKeywordPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
        => __result = CardBareKeywordDescriber.Decorate(__instance, __result);
}

/// <summary>升级预览的那份描述。</summary>
[HarmonyPatch(typeof(CardModel), "GetDescriptionForUpgradePreview")]
internal static class CardBareKeywordUpgradePreviewPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
        => __result = CardBareKeywordDescriber.Decorate(__instance, __result);
}
