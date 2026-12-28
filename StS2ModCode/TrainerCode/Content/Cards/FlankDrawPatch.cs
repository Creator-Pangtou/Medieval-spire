using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace TrainerMod.Content.Cards;

// DrawInternal 逐张调用 Add。只合并侧翼的检查，保留其他逐张抽牌钩子。
[HarmonyPatch(typeof(CardPileCmd), "DrawInternal")]
internal static class FlankDrawPatch
{
    internal sealed class Batch
    {
        internal int Depth;
        internal CardPile? ChangedHand;
    }

    private static readonly ConditionalWeakTable<PlayerCombatState, Batch> Batches = new();

    internal static void Prefix(Player player, out Batch? __state)
    {
        __state = player.PlayerCombatState is { } state ? Batches.GetOrCreateValue(state) : null;
        if (__state != null) __state.Depth++;
    }

    internal static bool Defer(Player player, CardPile hand)
    {
        if (player.PlayerCombatState is not { } state ||
            !Batches.TryGetValue(state, out var batch) || batch.Depth == 0) return false;
        batch.ChangedHand = hand;
        return true;
    }

    internal static void Postfix(Batch? __state, ref Task<IEnumerable<CardModel>> __result)
    {
        if (__state != null) __result = Complete(__state, __result);
    }

    private static async Task<IEnumerable<CardModel>> Complete(Batch batch, Task<IEnumerable<CardModel>> draw)
    {
        CardPile? hand = null;
        IEnumerable<CardModel> drawn;
        try { drawn = await draw; }
        finally
        {
            if (--batch.Depth == 0)
            {
                hand = batch.ChangedHand;
                batch.ChangedHand = null;
            }
        }
        // 先退出抽牌状态。第一张侧翼打出后可能再次改变手牌，逐张复核位置。
        if (hand != null)
            foreach (var flank in hand.Cards.OfType<FlankTrainer>().ToArray())
                await flank.CheckEdge();
        return drawn;
    }
}
