using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Cards;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 盗贼的技能牌自动播 cast 动画（对齐本体惯例：技能→Cast、能力→PowerUp、攻击→Attack）。
///
/// 本体是靠每张卡自己显式触发实现（117 张技能牌各写一行 TriggerAnim("Cast")，攻击牌由
/// DamageCmd.FromCard 自动发 "Attack"）。我们这边技能牌大多没写，表现为"打出技能牌角色不动"。
///
/// 这里挂在出牌入口 <see cref="CardModel.OnPlayWrapper"/> 上统一补一手，只处理本模组的技能牌。
/// 重复触发无害：驱动器对"同状态且正在播放"的请求直接跳过。
///
/// ⚠️ 这是 **ThiefMod 自己的一份**（与 Medieval Spire 的 SkillCastAnimPatch 同款）——
/// 两个模组各自独立，不能让一边去引用另一边的卡基类，否则会形成跨模组编译依赖。
/// 挂载目标必须是**声明该方法的类**（CardModel），写继承者能编译但运行解析不到。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
internal static class ThiefSkillCastAnimPatch
{
    [HarmonyPrefix]
    private static void Prefix(CardModel __instance)
    {
        if (__instance is not ThiefCard)
        {
            return;
        }

        if (__instance.Type != CardType.Skill)
        {
            return;
        }

        var owner = __instance.Owner;
        if (owner is null)
        {
            return;
        }

        _ = CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);
    }
}
