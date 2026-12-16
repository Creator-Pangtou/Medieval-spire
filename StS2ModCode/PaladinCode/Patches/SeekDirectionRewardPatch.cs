using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 「找寻方向」的待发遗物在下一场战斗结束时发放。
///
/// 用 <see cref="Hook.AfterCombatEnd"/> 的 **Prefix**：这是 async 方法，Postfix 会挂在
/// 状态机返回时而不是方法体跑完时；Prefix 在 body 之前同步执行，此时奖励界面还没生成，
/// `room.AddExtraReward` 会随房间存档一起保存，奖励界面存读档也不会丢。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
internal static class SeekDirectionRewardPatch
{
    [HarmonyPrefix]
    private static void Prefix(IRunState runState, ICombatState? combatState, CombatRoom room)
    {
        try
        {
            foreach (Player player in runState.Players)
            {
                int pending = SeekDirectionRewards.Consume(player);
                for (int i = 0; i < pending; i++)
                {
                    room.AddExtraReward(player, new RelicReward(player));
                }
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] SeekDirection reward failed: {e.Message}");
        }
    }
}
