using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 「多重抵御」的卡面追加行：场上有人打出过它时，**所有"能获得格挡的牌"**的描述末尾追加一行
/// 「熟练：这张牌获得的格挡 +N」（N = 场上所有玩家身上该 power 的层数之和）。
///
/// ## 为什么不是"打的时候给每张牌打个标记"
/// 那样**之后才抽到的牌**就漏了（设计稿写的是"所有人的可以获得格挡的卡牌"，是一条**持续生效**的规则）。
/// 这里改成**渲染时现算**：钩子/判定全部挂在 <see cref="LayeredDefensesPower"/> 上，
/// 描述这一侧只负责"看一眼场上有没有、有几层"，与 0 费那张「练习」的写法同源
/// （<see cref="PracticeMasteryTextPatch"/>：同样 postfix 私有方法 `GetDescriptionForPile`）。
///
/// ⚠️ 目标方法的第二个参数 `DescriptionPreviewType` 是 <c>CardModel</c> 的 private 嵌套枚举，
/// 没法直接写进特性里 → 用 `TargetMethods()` 动态解析（照抄「练习」那份的写法）。
/// 打**私有三参重载**是关键：公开的两参重载只是转调它，打私有那份才覆盖卡面/预览全部路径。
/// </summary>
[HarmonyPatch]
internal static class LayeredDefensesTextPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CardModel), "GetDescriptionForPile",
            [
                typeof(PileType),
                AccessTools.Inner(typeof(CardModel), "DescriptionPreviewType"),
                typeof(Creature)
            ]);
    }

    [HarmonyPostfix]
    private static void AppendLayeredDefensesText(CardModel __instance, ref string __result)
    {
        if (string.IsNullOrEmpty(__result)) return;

        //只给"能获得格挡的牌"加（引擎自带的标记，见 power 的注释）。
        if (!__instance.GainsBlock) return;

        //图鉴/卡牌奖励这类界面渲染的是**典范模型**（canonical）—— 对它取 Owner 会抛
        //CanonicalModelException（不是返回 null），而本补丁正跑在 `NCardGrid` 的建格循环里。
        if (__instance.IsCanonical) return;

        try
        {
            int amount = LayeredDefensesPower.AmountFor(__instance);
            if (amount <= 0) return;

            LocString text = new("cards", "STS2MOD-LAYERED_DEFENSES.masteryText");
            text.Add("Amount", amount);
            __result = __result + "\n" + text.GetFormattedText();
        }
        catch (System.Exception e)
        {
            //⚠️ 这里漏异常 = 整格卡面（标题/费用/关键词/描述）一起打断、卡上只剩本体兜底占位符
            //  「If you can read this, there is a bug.」（2026-10-14 图鉴实机踩到的那次就是这句）。
            //  宁可不加这一行，也绝不往外抛。
            Godot.GD.PushError($"[StS2Mod] LayeredDefensesTextPatch 异常: {e}");
        }
    }
}
