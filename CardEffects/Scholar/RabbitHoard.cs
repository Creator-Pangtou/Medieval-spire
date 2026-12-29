#nullable disable
using System;
using System.Threading;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace MedievalSpire.CardEffects.RabbitHoard;
internal static class Entry
{
    sealed record Source(CardModel Model, Vector2 Point);
    static readonly ConditionalWeakTable<CardModel, Source> Copies = new();
    static readonly System.Reflection.FieldInfo Speed = AccessTools.Field(typeof(NCardFlyVfx), "_speed");
    // Sample once per effect so changing preferences cannot move an active animation backward.
    static float PlaybackRate()
    {
        var mode = MegaCrit.Sts2.Core.Saves.SaveManager.Instance.PrefsSave.FastMode;
        return mode is MegaCrit.Sts2.Core.Settings.FastModeType.Fast or MegaCrit.Sts2.Core.Settings.FastModeType.Instant ? 2f : 1f;
    }
    internal static void Initialize(Harmony h)
    {
        try
        {
            Illustration.Load();

            h.Patch(AccessTools.Method(typeof(NPlayerHand), "Add"),
                postfix: new HarmonyMethod(typeof(Entry), nameof(InHand)));
            h.Patch(AccessTools.Method(typeof(NCardFlyVfx), "_Ready"),
                postfix: new HarmonyMethod(typeof(Entry), nameof(Flying)));
            GD.Print("[RabbitHoard] 0.5.0 ready");
        }
        catch (Exception e) { GD.PushWarning("[RabbitHoard] " + e); }
    }
    static bool Live(Node n) => GodotObject.IsInstanceValid(n) && n.IsInsideTree() && !n.IsQueuedForDeletion();
    static Vector2 Art(NHandCardHolder h)
    {
        var card = h.CardNode;
        var p = card.GetGlobalTransform() * (card.Size * new Vector2(.5f, .26f));
        p.Y = MathF.Min(p.Y, card.GetViewportRect().Size.Y - 54);
        return p;
    }
    internal static void Generated(CardModel src, CardModel card)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (NCombatRoom.Instance?.Ui.Hand.GetCardHolder(src) is NHandCardHolder h && Live(h))
                Copies.AddOrUpdate(card, new Source(src, Art(h)));
        }
        catch (Exception e) { GD.PushWarning("[RabbitHoard] " + e.Message); }
    }
    // Pair by object identity, never by the name of the card or by hand index.
    static Vector2 Take(CardModel copy, Source src)
    {
        Copies.Remove(copy);
        if (NCombatRoom.Instance?.Ui.Hand.GetCardHolder(src.Model) is NHandCardHolder h && Live(h)) return Art(h);
        return src.Point;
    }
    static void InHand(NCard card, NHandCardHolder __result)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (card?.Model == null || !Copies.TryGetValue(card.Model, out var src) || !Live(__result)) return;
            var h = __result;
            var from = Take(card.Model, src);
            float initial = h.Position.DistanceTo(h.TargetPosition);
            Jump(from, false, () =>
            {
                if (!Live(h) || h.CardNode != card) return (from, -1f);
                var delta = h.TargetPosition - h.Position;
                var end = Art(h) + h.GetParent<Control>().GetGlobalTransform().BasisXform(delta);
                end.Y = MathF.Min(end.Y, card.GetViewportRect().Size.Y - 54);
                // The holder eases exponentially. Log distance gives the jump a steady clock.
                float distance = delta.Length();
                initial = MathF.Max(initial, distance);
                float progress = initial <= 12 ? 1 : MathF.Log(initial / MathF.Max(10, distance)) / MathF.Log(initial / 10);
                return (end, progress);
            });
        }
        catch (Exception e) { GD.PushWarning("[RabbitHoard] " + e); }
    }
    static void Flying(NCardFlyVfx __instance, NCard ____card, Vector2 ____endPos, float ____duration, float ____speed, float ____accel)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var model = ____card?.Model;
            if (model == null || model.Pile?.Type != PileType.Discard || !Copies.TryGetValue(model, out var src)) return;
            var from = Take(model, src);
            float last = ____speed, travel = 0;
            // Integrate exactly the speed samples used by the game's randomized pile flight.
            Jump(from, true, () =>
            {
                if (!Live(__instance) || !Live(____card) || ____card.Model != model) return (____endPos, 1f);
                float now = (float)Speed.GetValue(__instance);
                travel += last * MathF.Max(0, now - last) / ____accel;
                last = now;
                return (____endPos, travel / ____duration);
            });
        }
        catch (Exception e) { GD.PushWarning("[RabbitHoard] " + e); }
    }
    static void Jump(Vector2 from, bool discard, Func<(Vector2 destination, float progress)> sample)
    {
        var ui = NCombatRoom.Instance.Ui;
        var ink = new Node2D { Name = "HoardRabbit", ZIndex = 3500 };
        ui.AddChild(ink);
        var inverse = ink.GetGlobalTransform().AffineInverse();
        var start = inverse * from;
        float rate = PlaybackRate();
        float u = 0, land = -1, time = 0;
        Vector2 end = start;
        GD.Print($"[RabbitHoard] launch x{rate} {(discard ? "discard" : "hand")} from {from}");
        ink.Draw += () => Illustration.Paint(ink, start, end, rate * u / (1 + (rate - 1) * u), land < 0 ? -1 : (time - land) * rate, discard);
        var tw = ink.CreateTween();
        tw.TweenMethod(Callable.From<float>(t =>
        {
            try
            {
                time = t;
                if (land < 0)
                {
                    var (dest, f) = sample();
                    if (f < 0 || !float.IsFinite(f)) { ink.QueueFree(); return; }
                    end = inverse * dest;
                    u = Math.Clamp(f, u, 1f);
                    if (u >= 1f) { u = 1; land = t; GD.Print($"[RabbitHoard] landed {dest} at {t:F3}s"); }
                }
                if (land >= 0 && (t - land) * rate > .23f) { ink.QueueFree(); return; }
                ink.QueueRedraw();
            }
            catch (Exception e) { GD.PushWarning("[RabbitHoard] " + e.Message); ink.QueueFree(); }
        }), 0f, 2.5f, 2.5);
        tw.TweenCallback(Callable.From(() => ink.QueueFree()));
    }
}

static class Illustration
{
    static Texture2D atlas;
    public static void Load()
    {
        using var input = typeof(Illustration).Assembly.GetManifestResourceStream("MedievalSpire.CardEffects.hare.png");
        using var buf = new System.IO.MemoryStream();
        input.CopyTo(buf);
        using var image = new Image();
        if (image.LoadPngFromBuffer(buf.ToArray()) != Error.Ok || image.GetWidth() != 2560 || image.GetHeight() != 2560)
            throw new InvalidOperationException("Rabbit atlas failed to load");
        atlas = ImageTexture.CreateFromImage(image);
    }
    static float Sat(float t) => Math.Clamp(t, 0, 1);
    public static void Paint(Node2D n, Vector2 start, Vector2 end, float u, float landed, bool discard)
    {
        float fade = landed < 0 ? 1 : Sat(1 - landed / .135f);
        if (fade <= 0) return;
        float dir = end.X >= start.X ? 1 : -1;
        float dx = MathF.Abs(end.X - start.X);
        float height = Math.Clamp(162 + dx * .18f, 204, discard ? 365 : 266);
        void Stamp(float f, float size, float alpha)
        {
            if (alpha <= .001f) return;
            int frame = Math.Clamp((int)MathF.Round(63 * f), 0, 63);
            var point = start.Lerp(end, f) + Vector2.Up * (4 * f * (1 - f) * height);
            float k = (.55f + .45f * Sat(f * 7)) * size * 1.09f;
            n.DrawSetTransform(point, 0, new Vector2(dir * k, k));
            n.DrawTextureRectRegion(atlas, new Rect2(-96, -96, 192, 192),
                new Rect2((frame % 8) * 320, (frame / 8) * 320, 320, 320), new Color(1, 1, 1, alpha));
        }
        float step = Math.Clamp(55f / MathF.Max(1, start.DistanceTo(end)), .042f, .105f);
        float wake = Sat(u * 9) * Sat((1 - u) * 7) * Math.Clamp(dx / 420, .42f, 1);
        for (int j = 3; j >= 1; j--)
        {
            float f = u - step * j;
            if (f > 0) Stamp(f, .99f - .07f * j, (j == 1 ? .17f : j == 2 ? .086f : .035f) * wake * Sat(f * 13));
        }
        Stamp(u, .46f + .54f * fade, fade);
        n.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
