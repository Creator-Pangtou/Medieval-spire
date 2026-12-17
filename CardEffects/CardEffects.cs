#nullable disable
using System;
using System.Threading;
using HarmonyLib;
using Godot;

namespace MedievalSpire.CardEffects;

public static class Bootstrap
{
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
        Install("PlagueDoctor", CyanPlague.Entry.Initialize);
        Install("Scholar/Rabbit", RabbitHoard.Entry.Initialize);
        Install("Bard/Segue", CombatFlourish.InstallScore);
        ScholarArcana.Entry.Initialize();
        PaladinRadiance.Entry.Initialize();
        GD.Print("[MedievalCardEffects] card-local effects initialized");
    }
}

