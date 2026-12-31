using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace TrainerMod.Systems;

// 同一扣费事件的其他监听（例如备用食物）可能先恢复能量。只记录扣费瞬间，
// 结算仍走呼应本身的 AfterEnergySpent，保留原版监听顺序。
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterEnergySpent))]
internal static class LastEnergySpent
{
    private static readonly ConditionalWeakTable<CardModel, Player> Spenders = new();

    private static void Prefix(CardModel __1, int __2)
    {
        if (__2 <= 0 || __1.RunState?.Players.Count is not > 1) return;
        var spender = __1.Owner;
        if (spender.PlayerCombatState?.Energy == 0)
            Spenders.AddOrUpdate(__1, spender);
        else
            Spenders.Remove(__1);
    }

    internal static bool ByTeammate(CardModel card, Player owner) =>
        Spenders.TryGetValue(card, out var spender) && spender != owner;
}
