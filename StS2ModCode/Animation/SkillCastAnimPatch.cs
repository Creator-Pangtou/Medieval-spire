using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Cards;
using StS2Mod.StS2ModCode.Cards;

namespace StS2Mod.StS2ModCode.Animation;

/// <summary>
/// 技能牌自动播 cast 动画（对齐本体惯例：技能→Cast、能力→PowerUp、攻击→Attack）。
///
/// 本体是靠**每张卡自己显式触发**实现的（117 张技能牌各写了一行 TriggerAnim("Cast")，
/// 攻击牌则由 DamageCmd.FromCard 自动发 "Attack"）。我们这边瘟疫医生的技能牌照做了，
/// 但吟游诗人的技能牌大多漏了——表现为"打出技能牌时角色一动不动"。
///
/// 所以挂在出牌入口 <see cref="CardModel.OnPlayWrapper"/> 上统一补一手，只处理**本模组的技能牌**，
/// 其余一律放行。重复触发无害：驱动器对"同状态且正在播放"的请求直接跳过，
/// 因此已经自己发过 Cast 的卡（赋格、瘟疫医生的技能牌）不会被重启动画。
///
/// ⚠️ 挂载目标必须是**声明该方法的类**（CardModel），写成继承者能编译但运行解析不到——
/// 那会让 PatchAll 抛异常、全模组补丁连坐（2026-09-27 踩过）。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
internal static class SkillCastAnimPatch
{
    [HarmonyPrefix]
    private static void Prefix(CardModel __instance)
    {
        // 只认本模组的卡：瘟疫医生（StS2Card）与吟游诗人（BardCard），不碰本体与其它模组
        if (__instance is not BardCard && __instance is not StS2Card)
        {
            return;
        }

        // 只有技能牌需要补：攻击牌由引擎在 DamageCmd.FromCard 里自动发 Attack，
        // 能力牌各自显式发 PowerUp（驱动器把 PowerUp 映射到 cast）。
        if (__instance.Type != CardType.Skill)
        {
            return;
        }

        var owner = __instance.Owner;
        if (owner is null)
        {
            return;
        }

        // 不 await：出牌流程不等动画（本体那些显式触发同理，动画时长由 CastAnimDelay 表达）
        _ = CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);
    }
}
