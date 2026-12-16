using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 尖叫（ShriekPower）通用化保护：本体实现写死 <c>((TerrorEel)Owner.Monster).TerrorState</c>，
/// 把尖叫挂到骇鳗以外的敌人时，一旦触发（HP≤层数）就会 InvalidCastException。
/// 药材「骇鳗眼」要求给随机敌人 25 层尖叫，所以这里只对**非骇鳗 owner** 接管：
/// 通用击晕（不取 TerrorState；出招途中按 <see cref="MonsterStun"/> 走状态机下一招，
/// 其余时机走本体默认的「已 roll 意图」）并移除 power；骇鳗本人仍走原版逻辑。
/// </summary>
[HarmonyPatch(typeof(ShriekPower), nameof(ShriekPower.AfterDamageReceived))]
internal static class ShriekArbitraryOwnerPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ShriekPower __instance, Creature target, DamageResult result, ref Task __result)
    {
        try
        {
            Creature? owner = __instance.Owner;
            if (owner == null)
                return true;
            //原配骇鳗：完全走原版。
            if (owner.Monster is TerrorEel)
                return true;

            __result = HandleGenericAsync(__instance, owner, target, result);
            return false;
        }
        catch (Exception e)
        {
            //补丁绝不能拖垮伤害流程；出问题就退回原版（原版对非骇鳗会抛，但至少不吞异常）。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 尖叫通用化补丁失败: {e.Message}");
            return true;
        }
    }

    private static async Task HandleGenericAsync(ShriekPower power, Creature owner, Creature target, DamageResult result)
    {
        try
        {
            if (target != owner || result.UnblockedDamage <= 0 || owner.CurrentHp > power.Amount)
                return;

            // 偷窃草蜢的飞行状态有独立的动画/边界容器（FlyingBounds）。直接 Stun 会让
            // 悬浮动画和击晕状态机互相等待 → 战斗卡死。原版 FlutterPower 的落地流程是
            // 先播 StunTrigger（回到地面 idle）再 Stun；这里对非原配 owner 的骇鳗眼
            // 复用同一套落地步骤。
            if (owner.Monster is ThievingHopper hopper)
            {
                await CreatureCmd.TriggerAnim(owner, "StunTrigger", 0.6f);
                if (hopper.MoveStateMachine?.StateLog.LastOrDefault() is not { } last) return;
                string nextState = last.GetNextState(owner, hopper.RunRng.MonsterAi);
                await CreatureCmd.Stun(owner, _ => Task.CompletedTask, nextState);
                hopper.IsHovering = false;
                SfxCmd.StopLoop(ThievingHopper.hoverLoop);
                power.Flash();
                await Cmd.Wait(0.25f);
                await PowerCmd.Remove(power);
                return;
            }

            power.Flash();
            //出招途中（荆棘反伤触发）时按状态机自然下一招收尾，避免下回合重复刚打完的招。
            await MonsterStun.StunAsync(owner);
            await PowerCmd.Remove(power);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 尖叫通用击晕失败: {e.Message}");
        }
    }
}
