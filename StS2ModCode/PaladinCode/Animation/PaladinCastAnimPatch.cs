using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Cards;

namespace StS2Mod.PaladinCode.Animation;

/// <summary>
/// 技能牌自动播 cast 动画、能力牌自动播 PowerUp（驱动器把 PowerUp 映射到 cast 状态）。
///
/// 本体惯例（与中古尖塔其他角色一致，查证自主模组 SkillCastAnimPatch 与本体重建源）：
///   · 攻击 → "Attack"：由 <c>DamageCmd.FromCard</c> 自动发，不需要处理；
///   · 技能 → "Cast"：本体让**每张技能牌自己** TriggerAnim("Cast")；圣骑士的卡没写，
///     统一在这里补一手（主模组对吟游诗人漏写的技能牌也是这么补的）；
///   · 能力 → "PowerUp"：本体同样各卡显式触发；圣骑士只有冲击/威严写了，
///     其余能力牌在这里统一补（PowerUp 与 Cast 在本体里共用同一个 Spine 状态，驱动器映射到 cast）。
///
/// 挂在出牌入口 <see cref="CardModel.OnPlayWrapper"/> 上，只处理本模组的卡，其余一律放行。
/// 不 await：出牌流程不等动画（本体那些显式触发同理，动画时长由 CastAnimDelay 表达）。
///
/// ⚠️ 挂载目标必须是**声明该方法的类**（CardModel），写成继承者能编译但运行解析不到。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
internal static class PaladinCastAnimPatch
{
    [HarmonyPrefix]
    private static void Prefix(CardModel __instance)
    {
        if (__instance is not PaladinCard)
        {
            return;
        }

        string? trigger = __instance.Type switch
        {
            CardType.Skill => "Cast",
            CardType.Power => "PowerUp",
            _ => null,
        };
        if (trigger is null)
        {
            return;
        }

        var owner = __instance.Owner;
        if (owner is null)
        {
            return;
        }

        _ = CreatureCmd.TriggerAnim(owner.Creature, trigger, owner.Character.CastAnimDelay);
    }
}
