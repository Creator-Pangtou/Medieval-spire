using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Utils;

// 守藏有来源牌，但没有出牌事件。只在本次格挡计算时补回来源，让预览与结算走同一套规则。
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyBlock))]
internal static class HoardBlock
{
    private sealed class Pending(CardModel source, Creature target, decimal amount)
    {
        internal readonly CardModel Source = source;
        internal readonly Creature Target = target;
        internal readonly decimal Amount = amount;
        internal int Consumed;
    }

    private static readonly AsyncLocal<Pending?> Current = new();

    internal static async Task GainAsync(CardModel source, Creature creature, decimal amount, bool fast)
    {
        var previous = Current.Value;
        var pending = new Pending(source, creature, amount);
        Current.Value = pending;
        try
        {
            await CreatureCmd.GainBlock(creature, amount, ValueProp.Move, cardPlay: null, fast);
        }
        finally
        {
            Interlocked.Exchange(ref pending.Consumed, 1);
            Current.Value = previous;
        }
    }

    [HarmonyPrefix]
    private static void Prefix(Creature target, decimal block, ValueProp props,
        ref CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != null || cardPlay != null || props != ValueProp.Move ||
            Current.Value is not { } pending || !ReferenceEquals(pending.Target, target) ||
            pending.Amount != block || Interlocked.Exchange(ref pending.Consumed, 1) != 0)
            return;

        cardSource = pending.Source;
    }
}
