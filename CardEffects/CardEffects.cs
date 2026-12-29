#nullable disable
using System;
using System.Threading;
using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;

namespace MedievalSpire.CardEffects;

public static class Bootstrap
{
    internal static bool Enabled => global::StS2Mod.ThiefCode.Config.ThiefConfig.EnableCardEffects;

    // Built-in slash and blunt effects are also used by the Tamer's commands.
    static void FilterHit(AttackCommand __instance)
    {
        if (!Enabled && __instance.HitVfx != null && __instance.ModelSource is CardModel card
            && card.GetType().Assembly == typeof(Bootstrap).Assembly)
            __instance.WithHitFx(null, __instance.HitSfx, __instance.TmpHitSfx);
    }

    const string Id = "edy.medieval.card-effects";
    static int started;
    public static void Initialize()
    {
        if (Interlocked.Exchange(ref started, 1) != 0 || Harmony.HasAnyPatches(Id)) return;
        var h = new Harmony(Id);
        void Install(string name, Action<Harmony> install)
        {
            try { install(h); }
            catch (Exception ex) { GD.PushWarning("[MedievalCardEffects] " + name + " " + ex); }
        }
        Install("Card hits", patches => patches.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(Bootstrap), nameof(FilterHit))));
        Install("PlagueDoctor", CyanPlague.Entry.Initialize);
        Install("Scholar/Rabbit", RabbitHoard.Entry.Initialize);
        Install("Bard/Segue", CombatFlourish.InstallScore);
        ScholarArcana.Entry.Initialize();
        PaladinRadiance.Entry.Initialize();
        GD.Print("[MedievalCardEffects] card-local effects initialized");
    }
}

