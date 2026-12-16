using System;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

/// <summary>
/// 「傲慢 + 白银熔炉」诊断日志（2026-12-05 玩家报告用）。
///
/// 有玩家报告：白银熔炉开局，第一个宝箱空（正常），但第二层的宝箱房跳过遗物后傲慢没变化。
/// 排查需要区分三件事到底断在哪一环，各端日志里只看得到第一环：
///  1. 宝箱房到底生成了几件遗物（本类）——0 件 = 上游（白银熔炉计数/房间钩子链）问题，根本没有可跳过的遗物；
///  2. 跳过投票有没有走到 <c>OnPicked</c>（<see cref="SquanderSkipVotePatch"/> → <c>Squander.OnRelicVote</c> 的日志）；
///  3. 变化有没有执行（<see cref="Squander.AfterRoomEntered"/> 的成功/失败日志）。
///
/// 只在**本地玩家牌组里有「傲慢」**时打印（其他角色/没有傲慢的玩家不刷屏）。
/// 纯日志补丁，不改任何游戏状态。
/// </summary>
[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), nameof(TreasureRoomRelicSynchronizer.BeginRelicPicking))]
internal static class SquanderTreasureDiagnosticsPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        try
        {
            if (RunManager.Instance?.State is not { } runState) return;
            Player? me = LocalContext.GetMe(runState);
            if (me == null) return;
            if (PileType.Deck.GetPile(me)?.Cards.OfType<Squander>().Any() != true) return;

            int count = RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics?.Count ?? 0;
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] [傲慢诊断] 宝箱房生成遗物 {count} 件（本地牌组含傲慢；0 件 = 没有可跳过的遗物）");
        }
        catch
        {
            //诊断日志绝不能影响宝箱流程。
        }
    }
}
