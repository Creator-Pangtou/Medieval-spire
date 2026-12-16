using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 宝箱遗物投票：把「是否主动跳过」记到牌组里的「傲慢」上。
///
/// 只能在这里记，不能等卡牌自己的房间钩子再查——进入下一个房间时，本次宝箱的
/// 投票早被下一次遗物选取清掉了。OnPicked 是联机动作，在所有客户端都会执行，
/// 记录的是同一个玩家、同一层，各端一致。
///
/// 跳过 → 记下当前楼层；拿遗物（包括跳过后又反悔去拿）→ 清掉标记。
/// </summary>
[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), nameof(TreasureRoomRelicSynchronizer.OnPicked))]
internal static class SquanderSkipVotePatch
{
    [HarmonyPostfix]
    private static void Postfix(Player player, int? index)
    {
        try
        {
            Squander.OnRelicVote(player, !index.HasValue);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] SquanderSkipVotePatch failed: {e.Message}");
        }
    }
}
