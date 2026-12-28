using System;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Runs;

namespace TrainerMod;

// Resolve APIs added after 0.111 without making them load-time dependencies.
internal static class TrainerCompat
{
    private static readonly Type? HitType = typeof(CardModel).Assembly.GetType(
        "MegaCrit.Sts2.Core.Localization.DynamicVars.HitCountVar");
    internal static DynamicVar Hits(int n) => HitType == null ? new DynamicVar("Hits", n)
        : (DynamicVar)Activator.CreateInstance(HitType, "Hits", n)!;

    private static readonly Func<CardModel, IRunState, bool>? Allowed =
        typeof(CardModel).GetMethod("IsAllowedInRun", [typeof(IRunState)])?.CreateDelegate<Func<CardModel, IRunState, bool>>();
    internal static bool InRun(CardModel card, Player player) => Allowed?.Invoke(card, player.RunState) ??
        (player.RunState.Players.Count > 1 ? card.MultiplayerConstraint != CardMultiplayerConstraint.SingleplayerOnly
            : card.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly);

    private static readonly Func<Creature, CardModel, bool, Task>? KillWithSource =
        typeof(CreatureCmd).GetMethod("Kill", [typeof(Creature), typeof(CardModel), typeof(bool)])?
            .CreateDelegate<Func<Creature, CardModel, bool, Task>>();
    internal static Task Sacrifice(Creature pet, CardModel source) =>
        KillWithSource?.Invoke(pet, source, false) ?? CreatureCmd.Kill(pet);

    private static readonly System.Reflection.MethodInfo? AlignBelow =
        AccessTools.Method(typeof(NHoverTipSet), "SetAlignmentBelow", [typeof(Vector2)]);
    internal static void Align(NHoverTipSet? tips, Vector2 position)
    {
        if (tips != null) AlignBelow?.Invoke(tips, [position]);
    }
}
