using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 精炼混沌（DistilledChaos）等"从抽牌堆连续自动打出"的批次：在批次开始前记录
/// 玩家能量，整批牌共用这个快照判定落幕；批次结束后清除。
///
/// 只接管本体 <c>CardPileCmd.AutoPlayFromDrawPile</c> 的 5 参重载（0.111/0.113 都有，
/// 精炼混沌两版都调它）。异步上下文隔离嵌套批次；不改变原方法行为。
/// 其他单张自动打出（乐曲抽到即打）没有批次快照，仍走实时能量，行为不变。
/// </summary>
[HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.AutoPlayFromDrawPile),
    new[] { typeof(PlayerChoiceContext), typeof(Player), typeof(int), typeof(CardPilePosition), typeof(bool) })]
internal static class AutoPlayFromDrawPileSnapshotPatch
{
    [HarmonyPrefix]
    private static void Prefix(Player player, out AutoPlayEnergySnapshot.Batch? __state)
        => __state = AutoPlayEnergySnapshot.Enter(player);

    [HarmonyFinalizer]
    private static void Finalizer(AutoPlayEnergySnapshot.Batch? __state)
        => AutoPlayEnergySnapshot.Restore(__state);
}
