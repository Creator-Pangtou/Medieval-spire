using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 振翅（FlutterPower）通用化保护：本体在层数耗尽时写死
/// <c>((ThievingHopper)Owner.Monster).IsHovering</c> 与偷窃草蜢的悬浮音效，
/// 把振翅挂到其他敌人时会在破防瞬间 InvalidCastException。
/// 药材「草蜢翅膀」要求给随机敌人 5 层振翅，所以只对**非偷窃草蜢 owner** 接管：
/// 正常减层，破防时通用击晕；原配偷窃草蜢仍走原版。
/// </summary>
[HarmonyPatch(typeof(FlutterPower), nameof(FlutterPower.AfterDamageReceived))]
internal static class FlutterArbitraryOwnerPatch
{
    [HarmonyPrefix]
    private static bool Prefix(FlutterPower __instance, Creature target, DamageResult result, ValueProp props,
        ref Task __result)
    {
        try
        {
            Creature? owner = __instance.Owner;
            if (owner == null)
                return true;
            //原配偷窃草蜢：完全走原版。
            if (owner.Monster is ThievingHopper)
                return true;

            __result = HandleGenericAsync(__instance, owner, target, result, props);
            return false;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 振翅通用化补丁失败: {e.Message}");
            return true;
        }
    }

    private static async Task HandleGenericAsync(FlutterPower power, Creature owner, Creature target,
        DamageResult result, ValueProp props)
    {
        try
        {
            if (target != owner || result.UnblockedDamage == 0 || !props.IsPoweredAttack())
                return;

            await PowerCmd.Decrement(power);
            if (power.Amount <= 0)
            {
                power.Flash();
                await MonsterStun.StunAsync(owner);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 振翅通用击晕失败: {e.Message}");
        }
    }
}
