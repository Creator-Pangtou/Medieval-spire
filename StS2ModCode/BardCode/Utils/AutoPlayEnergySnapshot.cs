using System.Threading;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Players;

namespace StS2Mod.BardCode.Utils;

/// <summary>
/// 一批"从抽牌堆连续自动打出"的牌（本体精炼混沌：顶部 3 张；以及同类的
/// <c>CardPileCmd.AutoPlayFromDrawPile</c> 调用方）共享的资源快照。
///
/// 为什么需要：<see cref="Cards.BardCard.IsFinale"/> 的判定是"打出前剩余能量恰好
/// 等于本牌费用"。普通自动打出（乐曲）没有批量概念，实时能量就是打出前能量；
/// 但精炼混沌会**先把整批牌搬进结算堆、再逐张免费打出**——如果前一张牌的落幕/
/// 其他效果改了能量，后一张牌看到的实时能量就不再是"这一批开始前的能量"，
/// 落幕会被打掉（作者 2026-12-04 实机：精炼混沌无法正常触发落幕）。
///
/// 口径：整批牌都用**批次开始前**的能量判定落幕。批次结束（Task 完成）后清除，
/// 不影响之后的单张自动打出。
/// </summary>
internal static class AutoPlayEnergySnapshot
{
    internal sealed record Batch(Player Player, int Energy);
    private static readonly AsyncLocal<Batch?> Current = new();

    // 异步方法在首次挂起时捕获当前上下文。Harmony 在方法返回 Task 时立即恢复调用者。
    internal static Batch? Enter(Player player)
    {
        Batch? previous = Current.Value;
        Current.Value = player.PlayerCombatState is { } state ? new(player, state.Energy) : null;
        return previous;
    }

    internal static void Restore(Batch? previous) => Current.Value = previous;

    public static bool TryGet(Player player, out int energy)
    {
        var batch = Current.Value;
        energy = batch?.Energy ?? 0;
        return batch?.Player == player;
    }

    // 乐曲、卡农等二次触发的单牌使用实时能量，返回后调用者继续原批次。
    internal static async Task PlaySingle(PlayerChoiceContext context, CardModel card)
    {
        var previous = Current.Value;
        Current.Value = null;
        try { await CardCmd.AutoPlay(context, card, null); }
        finally { Restore(previous); }
    }
}
