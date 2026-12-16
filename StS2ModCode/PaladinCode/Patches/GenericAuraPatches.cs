using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 自动打出时给 generic aura 补目标。
///
/// **2026-11-20 作者口径：手动打出光环牌与普通牌完全一致**——保留原牌的
/// <c>TargetType</c>，需要选目标的牌照常弹目标选择；旧版把 AnyEnemy 改成 RandomEnemy、
/// AnyAlly/AnyPlayer 改成 Self，会让这类牌在手牌里直接变成无目标、跳过选目标（已移除）。
///
/// 这里只在**引擎没给目标**（target == null）时才随机；手动打出由玩家选好的目标原样保留。
/// 光环堆触发不走 OnPlayWrapper（<see cref="GenericAura.Trigger"/> 自己选目标），不受影响。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
internal static class GenericAuraTargetInjectionPatch
{
    [HarmonyPrefix]
    private static void Prefix(CardModel __instance, ref Creature? target)
    {
        if (target is not null) return;
        if (__instance.Owner is not { } owner) return;
        if (GenericAura.StateFor(__instance) is not { } state) return;

        target = GenericAura.PickTargetForPlay(owner, state.OriginalTargetType, null);
    }
}

/// <summary>
/// 复制品继承通用光环：音乐盒等遗物用 <see cref="CardModel.CreateClone"/> 复制打出的攻击牌。
/// 克隆会复制本地关键词，但 <see cref="GenericAura"/> 的实例状态（目标类型/持续回合）
/// 不会跟着克隆走 —— 这里在克隆完成后补上，复制品才会显示「光环」并按光环牌结算。
/// <c>CreateDupe</c> 内部也调用 <c>CreateClone</c>，因此一并覆盖。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.CreateClone))]
internal static class GenericAuraClonePatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, CardModel __result)
        => GenericAura.CopyStateToClone(__instance, __result);
}
