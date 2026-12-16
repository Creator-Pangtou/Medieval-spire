using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 法术透支：**不改费用，只放行资源校验**。
///
/// 为什么不做成费用减免：那会让卡面数字随当前能量变化（能量不够时显示成"你现在付得起的数"），
/// 玩家反而看不出会吃几层枯竭。这里改成：
///   · 卡面显示**真实费用**（基础 + 一切减费改费，被降到 0 就显示 0），透支不改写它；
///   · 能量不足时清掉 <c>UnplayableReason.EnergyCostTooHigh</c> 这一位 → 手牌的高亮/费用颜色
///     都按"可打出"走（`NHandCardHolder` 的 `CardHighlight` 与 `CardCostHelper.GetEnergyCostColor`
///     都只看 `CanPlay` 的这一位）；
///   · 真正扣费仍是 `LoseEnergy`（内部 clamp 到 0，所以只扣得掉现有的能量）；
///   · 结算见 <see cref="ScholarCard.AfterCardPlayed"/> / <see cref="Powers.OverdraftWatchPower"/>。
///
/// **出牌前快照**分两步：
///   · 这里（`HasEnoughResourcesFor` 后置）只做"未锁定才写"的兜底快照；
///   · **真正的出手时刻由 <see cref="SpellSpendSnapshotPatch"/> 在 `CardModel.SpendResources`
///     前缀锁定**——扣能量之后的复查（手牌高亮刷新、第三方 mod 的"还能不能打"扫描）会把
///     快照覆盖成"扣费后的能量"，导致凭空多算枯竭（2026-12-01 作者实机：装「别结束回合」mod 后
///     3 能量打 2 费魔弹术，扣完剩 1 → 差额被算成 2−1=1 层枯竭）。
/// （法力机制 2026-11-29 已删除：法术只吃能量，不再有法力快照与替换扣费。）
///
/// 只清 `EnergyCostTooHigh`，其它位（不能打出 / 被 hook 拦）一概保留。
/// </summary>
[HarmonyPatch(typeof(PlayerCombatState), nameof(PlayerCombatState.HasEnoughResourcesFor))]
internal static class SpellOverdraftPatch
{
    [HarmonyPostfix]
    private static void AllowOverdraft(CardModel card, ref UnplayableReason reason, ref bool __result)
    {
        // 判据是**关键词**而不是 ScholarCard：抄录可以给本体卡临时加上法术词条，
        // 那些卡同样能透支，透支层数由 OverdraftWatchPower 结算（学者牌仍走自己的字段）。
        if (!SpellRules.IsSpell(card)) return;

        // 出牌前快照（所有法术）。这一步只是兜底：已被出牌瞬间锁定时不会覆盖
        // （扣费后的复查会把能量写成扣除后的值，见类注释）。
        if (card is ScholarCard scholar)
        {
            scholar.CaptureEnergyBeforeSpend();
        }
        else
        {
            SpellRules.Capture(card);
        }

        if (__result) return;
        if (!reason.HasFlag(UnplayableReason.EnergyCostTooHigh)) return;

        reason &= ~UnplayableReason.EnergyCostTooHigh;
        if (reason == UnplayableReason.None)
        {
            __result = true;
        }
    }
}

/// <summary>
/// **出牌瞬间的快照锁**：`CardModel.SpendResources` 前缀（扣能量之前）写入
/// 「出牌前能量 / 真实费用」并锁定，直到 AfterCardPlayed 消费。
///
/// 为什么必须有：`HasEnoughResourcesFor` 会在任意时刻被手牌 UI 高亮刷新、
/// 以及第三方 mod 的"还能不能打"扫描调用。`SpendResources` 扣完能量后如果还有一次复查，
/// 快照就会被覆盖成"扣费后的能量"——完整能量打出的牌也会被算出 1 层枯竭
/// （2026-12-01 作者实机：3 能量打 2 费魔弹术，扣完剩 1，复查把快照写成 1 → 2−1=1）。
/// 锁定后这些复查一律忽略；下一次真实出牌的 SpendResources 会重新写并重新锁定
/// （即使上一次出牌异常中断留下旧锁，也会被下一次覆盖）。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.SpendResources))]
internal static class SpellSpendSnapshotPatch
{
    [HarmonyPrefix]
    private static void CaptureAtSpend(CardModel __instance)
    {
        if (!SpellRules.IsSpell(__instance)) return;

        if (__instance is ScholarCard scholar)
        {
            scholar.CaptureEnergyAtSpend();
        }
        else
        {
            SpellRules.CaptureAtSpend(__instance);
        }
    }
}
