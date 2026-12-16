using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers.Models;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 回声牌费用保底的**真正兜底**：在引擎算完费用之后，把结果钉回 ≥1。
///
/// 为什么不能只靠 <see cref="Cards.BardCard.TryModifyEnergyCostInCombatLate"/>：
/// 那个钩子是**逐个监听者轮流写同一个变量**的（见 Hook.ModifyEnergyCostInCombat）——
///
/// <code>
/// foreach (var item in IterateCombatHookListeners(combatState))
///     item.TryModifyEnergyCostInCombatLate(card, modifiedCost, out modifiedCost);   // 后写者赢
/// </code>
///
/// 谁在列表里靠后谁说了算。我们**不是**最后一个：监听顺序是「所有生物的能力 → 遗物/药水 → 卡牌」，
/// 能力类里就有 FreeSkillPower / FreeAttackPower / CorruptionPower 这些"把牌变成 0 费"的，
/// 而卡牌本身、以及别的模组，都可能排在我们后面。所以那张 override 只是"尽量早地说一句"，
/// 不是最终裁决——曾经把它当成"最后一句话"是错的。
///
/// 这里改成给 `Hook.ModifyEnergyCostInCombat` 挂**后置**补丁：它在 Early 与 Late 两轮全部跑完之后
/// 才返回，所以无论谁想把它压到 0，都会在最后被抬回 1。这是唯一与顺序无关的位置。
///
/// ⚠️ 「不可打出的牌」的判据是**卡牌本身的费用**（`EnergyCost.Canonical &lt; 0`），
/// 不是钩子算出来的结果——这一条是踩出来的：
///  · 引擎在 `Hook.ModifyEnergyCostInCombat` 开头写着 `if (originalCost &lt; 0m) return originalCost;`，
///    **负数会提前 return，任何监听者都没机会说话**；
///  · 而摇篮曲这类"每次打出本回合 -1"的回声牌，连打到第 4 次时本回合累计就是 -4，
///    原始费用变成 **-1** → 引擎原样返回 → 原先按 `__result &lt; 0` 放行的写法正好把它一起放过 ✗
///    → 最后 `Math.Max(0, ...)` 落到 **0 费**（保底形同虚设）。
///  · 改成看卡牌自己的费用后：自己减到负数会被抬回 1，真正不可打出的牌（原始费用为负）依然不碰。
/// 已经是 ≥1 的不用管（别人抬过或本来就这么贵）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyEnergyCostInCombat))]
internal static class EchoCostFloorPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel card, ref decimal __result)
    {
        if (__result >= 1m) return;      // 已经够贵
        if (card.EnergyCost.Canonical < 0) return;   // 不可打出的牌看**原始费用**，不看结果（见类注释）

        if (!MelodyHelper.HasLocalKeyword(card, BardKeywords.Echo)) return;

        __result = 1m;
    }
}

/// <summary>
/// 回声费用保底的**着色旁路**：卡面费用文字的**颜色**判断走的是
/// <c>CardCostHelper.GetEnergyCostColor</c> → 私有 <c>TryModifyEnergyCostWithHooks</c>，
/// 而那个方法是**逐个监听者直调** <c>TryModifyEnergyCostInCombat(Late)</c> 的，
/// **不经过** <c>Hook.ModifyEnergyCostInCombat</c> 这个包装方法 ——
/// 所以上面那条补丁够不到它，非吟游卡的回声牌会出现"实付 1 费、卡面数字也是 1，
/// 但**颜色**按未保底的值算"的错位（2026-10-14 作者追问"回声是否对所有牌生效"时查出）。
///
/// 这里补上同一道保底，判据/边界与上面逐字一致（不可打出的牌看**原始费用**、已经 ≥1 的不碰）。
/// 返回 true = 告诉调用方"价格被钩子改过"，让它走"被改价"那个变色分支 ——
/// 与吟游卡自己的覆写给出的一样（它们的覆写正好就在"被直调的那批监听者"里，所以它们本来就对）。
///
/// ⓘ 两个版本（0.107 / 0.111）里这个方法的签名与名字都没变 → **不需要 `#if BETA`**。
/// </summary>
[HarmonyPatch(typeof(CardCostHelper), "TryModifyEnergyCostWithHooks")]
internal static class EchoCostFloorColorPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel card, ref decimal hookModifiedCost, ref bool __result)
    {
        if (hookModifiedCost >= 1m) return;
        if (card.EnergyCost.Canonical < 0) return;
        if (!MelodyHelper.HasLocalKeyword(card, BardKeywords.Echo)) return;

        hookModifiedCost = 1m;
        __result = true;
    }
}
