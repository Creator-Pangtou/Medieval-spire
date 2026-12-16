using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 失衡（<see cref="ImbalancedPower"/>）通用化：本体的失衡是 BowlbugRock（瓢虫岩）专属机制——
/// 它的攻击被满格挡后走 <c>IsOffBalance = true</c>，由它自己的状态机进 DIZZY_MOVE。
/// 对**非 BowlbugRock** 的敌人（本模组「抽骨」会把失衡挂给任意敌人），本体退化成分支
/// <c>CreatureCmd.Stun(owner)</c>：此时怪物正在出招，默认后续状态是「刚打完的这一招」，
/// 击晕结束后它会把这招再打一遍，而不是继续状态机的下一招——玩家看到的就是「意图被影响了」。
///
/// 这里只接管非 BowlbugRock owner：Flash 后改用 <see cref="MonsterStun"/>，
/// 出招途中传入状态机自然的下一个状态；原配 Boss 依旧走原版 IsOffBalance 分支。
/// </summary>
[HarmonyPatch(typeof(ImbalancedPower), nameof(ImbalancedPower.AfterDamageGiven))]
internal static class ImbalanceArbitraryOwnerPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ImbalancedPower __instance, Creature? dealer, DamageResult result, ref Task __result)
    {
        try
        {
            Creature? owner = __instance.Owner;
            //玩家 / 取不到怪物：保持原版行为。
            if (owner?.Monster is null)
                return true;
            //原配瓢虫岩：把 IsOffBalance 置真，完全走原版。
            if (owner.Monster is BowlbugRock)
                return true;
            if (dealer != owner || !result.WasFullyBlocked)
                return true;

            __result = HandleGenericAsync(__instance, owner);
            return false;
        }
        catch (Exception e)
        {
            //补丁绝不能拖垮伤害流程；失败就退回原版。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 失衡通用化补丁失败: {e.Message}");
            return true;
        }
    }

    private static async Task HandleGenericAsync(ImbalancedPower power, Creature owner)
    {
        try
        {
            power.Flash();
            //出招途中击晕：按状态机自然下一招收尾，避免下回合重复刚打完的招。
            await MonsterStun.StunAsync(owner);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 失衡通用击晕失败: {e.Message}");
        }
    }
}
