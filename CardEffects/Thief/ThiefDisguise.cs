#nullable disable
using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models.Characters;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
namespace MedievalSpire.CardEffects.ThiefDisguise;
internal static class Entry
{
    static readonly ConditionalWeakTable<NCreature, Wardrobe> Active = new();
    internal static void Replay(CardModel card)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var node = NCombatRoom.Instance?.GetCreatureNode(card.Owner.Creature);
            if (node != null && Active.TryGetValue(node, out var w) && w.Held) w.Begin();
        }
        catch (Exception e) { GD.PushWarning("[ThiefDisguise] repeat " + e.Message); }
    }
    internal static void Applied(PowerModel power)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (!Wardrobe.Supported) return;
            var node = NCombatRoom.Instance?.GetCreatureNode(power.Owner);
            if (node == null) return;
            if (Active.TryGetValue(node, out var old))
            {
                if (old.Power == power && old.Held) return;
                old.Restore();
            }
            var state = new Wardrobe(node, power);
            Active.Add(node, state);
            state.Begin();
        }
        catch (Exception e) { GD.PushWarning("[ThiefDisguise] apply " + e.Message); }
    }
    internal static void Removed(Creature oldOwner, PowerModel power)
    {
        try
        {
            var node = NCombatRoom.Instance?.GetCreatureNode(oldOwner);
            if (node != null && Active.TryGetValue(node, out var w) && w.Power == power) w.EndPower();
        }
        catch (Exception e) { GD.PushWarning("[ThiefDisguise] remove " + e.Message); }
    }
    internal static void Done(NCreature node, Wardrobe state)
    {
        if (Active.TryGetValue(node, out var w) && w == state) Active.Remove(node);
    }
}
sealed class Wardrobe
{
    static readonly MethodInfo SetVisual = AccessTools.PropertySetter(typeof(NCreature), "Visuals");
    static readonly FieldInfo Animator = AccessTools.Field(typeof(NCreature), "_spineAnimator");
    public static bool Supported => SetVisual != null && Animator?.FieldType == typeof(CreatureAnimator);
    readonly NCreature node;
    public readonly PowerModel Power;
    readonly NCreatureVisuals original;
    readonly object originalAnimator;
    readonly bool visible;

    NCreatureVisuals costume;
    Node2D cloth;
    bool ended, returning;
    float phase;
    public Wardrobe(NCreature n, PowerModel power)
    {
        node = n; Power = power; original = n.Visuals; originalAnimator = Animator.GetValue(n);
        visible = original.Visible;
        node.TreeExiting += Exit;
    }
    static bool Valid(Node n) => GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion();
    public bool Held => !ended && !returning && Valid(node) && node.Entity.Powers.Contains(Power);
    void Exit() { Restore(); }
    void DropCurtain()
    {
        var c = cloth; cloth = null;
        if (Valid(c)) { c.Hide(); c.QueueFree(); }
    }
    public void EndPower()
    {
        if (ended || returning) return;
        returning = true;
        try
        {
            if (!Valid(node) || NCombatRoom.Instance == null) { Restore(); return; }
            if (Valid(cloth) && phase <= .385f)
            {
                if (phase >= .21f) Unmask();
                return;
            }
            if (costume == null) { Restore(); return; }
            Begin();
        }
        catch (Exception e) { GD.PushWarning("[ThiefDisguise] return " + e.Message); Restore(); }
    }
    public void Begin()
    {
        DropCurtain();
        phase = 0;
        var room = NCombatRoom.Instance;
        if (room == null || ended) return;
        var target = returning ? null : Pick();
        var ink = new Node2D { Name = "DisguiseCurtain" };
        cloth = ink;
        room.CombatVfxContainer.AddChild(ink);
        var bottom = node.GetBottomOfHitbox();
        float h = Math.Clamp((bottom - node.GetTopOfHitbox()).Length() * 1.42f, 355, 630);
        float width = Math.Clamp(MathF.Max(h * .97f, node.Hitbox.Size.X * 1.41f), 340, 720);
        float time = 0;
        bool changed = false;
        ink.Draw += () => Curtain.Draw(ink, time, width, h);
        ink.GlobalPosition = bottom;
        bool fast = SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
        ink.CreateTween().TweenMethod(Callable.From<float>(x =>
        {
            if (ended || cloth != ink) return;
            try
            {
                if (!returning && !Held) { EndPower(); if (ended || cloth != ink) return; }
                ink.GlobalPosition = node.GetBottomOfHitbox();
                phase = time = x;
                if (!changed && x >= .21f)
                {
                    changed = true;
                    if (returning) Unmask(); else Change(target);
                }
                if (x >= .835f)
                {
                    if (returning) Restore(); else DropCurtain();
                }
                else ink.QueueRedraw();
            }
            catch (Exception e) { GD.PushWarning("[ThiefDisguise] draw " + e.Message); Restore(); }
        }), 0f, .84f, fast ? .36 : .84);
    }
    // Stable across machines. Never sample the run's random streams or local unlocks.
    static ulong Mix(ulong x)
    {
        unchecked
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }
    internal static int Slot(ulong seed, ulong player, int floor, int count, int choices)
    {
        ulong key = Mix(Mix(Mix(seed) ^ player) ^ (uint)floor);
        int slot = (int)(key % (ulong)choices);
        for (int i = 1; i < count; i++)
        {
            int other = (int)(Mix(key ^ (uint)i) % (ulong)(choices - 1));
            slot = other >= slot ? other + 1 : other;
        }
        return slot;
    }
    CharacterModel Pick()
    {
        var player = node.Entity.Player;
        var run = player.RunState;
        int plays = CombatManager.Instance.History.CardPlaysStarted.Count(e =>
            e.Actor == node.Entity && e.CardPlay.Card is StS2Mod.ThiefCode.Cards.Disguise);
        var fool = ModelDb.AllCharacters.FirstOrDefault(c => c.GetType().FullName == "MegaCrit.Sts2.Core.Models.Characters.Fool");
        return Slot(run.Rng.Seed, player.NetId, run.TotalFloor, plays, fool == null ? 5 : 6) switch
        {
            0 => ModelDb.Character<Ironclad>(),
            1 => ModelDb.Character<Silent>(),
            2 => ModelDb.Character<Regent>(),
            3 => ModelDb.Character<Necrobinder>(),
            4 => ModelDb.Character<Defect>(),
            _ => fool
        };
    }
    void Change(CharacterModel model)
    {
        NCreatureVisuals next = null;
        var prior = node.Visuals;
        var animator = Animator.GetValue(node);
        try
        {
            next = model.CreateVisuals();
            if (!Valid(next) || next.GetParent() != null) { next = null; throw new InvalidOperationException("Native visual unavailable"); }
            next.Hide();
            node.AddChild(next);
            node.MoveChild(next, 0);
            next.Transform = prior.Transform;
            next.Modulate = prior.Modulate;
            if (!Valid(next.Body) || !Valid(next.VfxSpawnPosition) || !Valid(next.Bounds))
                throw new InvalidOperationException("Missing combat body");
            CreatureAnimator driver = null;
            if (next.HasSpineAnimation) driver = model.GenerateAnimator(next.SpineBody, node.Entity);
            else if (next.Body is Sprite2D sprite && sprite.Texture == null) throw new InvalidOperationException("Missing sprite");
            if (!Held) { next.QueueFree(); return; }
            SetVisual.Invoke(node, new object[] { next });
            Animator.SetValue(node, driver);
            prior.Hide();
            next.Visible = visible;
            if (prior != original) prior.QueueFree();
            costume = next;
            GD.Print("[ThiefDisguise] wearing " + model.GetType().Name);
            return;
        }
        catch (Exception e)
        {
            if (Valid(next)) { next.Hide(); next.QueueFree(); }
            if (node.Visuals == next)
            {
                SetVisual.Invoke(node, new object[] { prior });
                Animator.SetValue(node, animator);
                prior.Visible = visible;
            }
            GD.PushWarning("[ThiefDisguise] skip " + model.GetType().Name + " " + e.Message);
        }
    }
    void Unmask()
    {
        if (GodotObject.IsInstanceValid(node))
        {
            if (costume != null && node.Visuals == costume && Valid(original))
            {
                if (Valid(costume))
                {
                    original.Transform = costume.Transform;
                    original.Modulate = costume.Modulate;
                }
                SetVisual.Invoke(node, new object[] { original });
                Animator.SetValue(node, originalAnimator);
                original.Visible = visible;
            }
        }
        if (Valid(costume)) { costume.Hide(); costume.QueueFree(); }
        costume = null;
    }
    public void Restore()
    {
        if (ended) return;
        ended = true;
        try
        {
            DropCurtain();
            if (GodotObject.IsInstanceValid(node)) node.TreeExiting -= Exit;
            Unmask();
        }
        catch (Exception e) { GD.PushWarning("[ThiefDisguise] restore " + e.Message); }
        finally { Entry.Done(node, this); }
    }
}
static class Curtain
{
    static float S(float v) => Math.Clamp(v, 0, 1);
    static float E(float v) { v = S(v); return v * v * (3 - 2 * v); }
    public static void Draw(Node2D n, float t, float width, float height)
    {
        float a = E(t / .085f) * (1 - E((t - .69f) / .148f));
        if (a < .001f) return;
        float close = E(t / .19f), open = E((t - .385f) / .32f);
        float cover = close * (1 - open);
        float w = width * .5f, y = -height - 16 * (1 - close) - 34 * open, baseY = 12 - 42 * open;
        Color C(int col, float opacity = 1) => new(((col >> 16) & 255) / 255f, ((col >> 8) & 255) / 255f, (col & 255) / 255f, a * opacity);
        void Line(Vector2 p, Vector2 q, float size, int col, float opacity = 1) => n.DrawLine(p, q, C(col, opacity), size, true);
        void Tri(Vector2 p, Vector2 q, Vector2 r, int col, float opacity = 1)
        {
            if (MathF.Abs((q - p).Cross(r - p)) > .02f) n.DrawPolygon(new[] { p, q, r }, new[] { C(col, opacity) });
        }
        void Quad(Vector2 p, Vector2 q, Vector2 r, Vector2 s, int c)
        {
            Tri(p, q, r, c); Tri(p, r, s, c);
        }
        Vector2 left = new(-w - 16, y), right = new(w + 16, y);
        Line(left, right, 11, 0x19151f); Line(left, right, 5, 0x987448);
        Line(left + Vector2.Up * 2, right + Vector2.Up * 2, 1.6f, 0xffdfa1);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var finial = new Vector2((w + 23) * sign, y);
            n.DrawCircle(finial, 10, C(0x8a5e36)); n.DrawCircle(finial + new Vector2(-2, -3), 6, C(0xf4cc84));
            Vector2 P(float u, float v)
            {
                float bend = MathF.Sin(v * MathF.PI) * .055f * open;
                float x = w * (1 - u * (.115f + .927f * cover) + bend * u + .038f * v);
                float hem = 6 * MathF.Cos(u * Mathf.Tau * 5) + 10 * u * open;
                return new Vector2(sign * x, y + 7 + (baseY - y + hem) * v);
            }
            for (int i = 0; i < 60; i++)
            {
                float p = i / 60f, q = (i + 1) / 60f;
                float shade = .5f + .5f * MathF.Sin(i * Mathf.Tau / 12 + .36f);
                int tone = (int)(4 + 22 * shade * shade);
                int rgb = (tone << 16) | ((tone + 1) << 8) | (tone + 6 + (int)(shade * 6));
                Quad(P(p, 0), P(q, 0), P(q, 1), P(p, 1), rgb);
                Line(P(p, .933f), P(q, .933f), 1.6f, 0xae8958, .85f);
                Line(P(p, .952f), P(q, .952f), 1, 0xe6be78, .6f);
            }
            Line(P(1, 0), P(1, 1), 3.7f, 0x644427);
            Line(P(.997f, 0), P(.997f, 1), 1.4f, 0xe6be78);
            for (int i = 0; i <= 5; i++)
            {
                var p = P(i / 5f, 0) + Vector2.Up * 5;
                n.DrawArc(p, 6, 0, Mathf.Tau, 14, C(0xcc9c54), 2, true);
            }
            for (int j = 0; j < 25; j++)
            {
                Vector2 Tassel(float z) => P(z, .075f + .085f * MathF.Sin(z * MathF.PI));
                Line(Tassel(j / 25f), Tassel((j + 1) / 25f), 1.8f, 0xb98d50);
            }
            var hook = P(.5f, .16f);
            Line(hook, hook + Vector2.Down * 17, 2, 0xc79856);
            Tri(hook + new Vector2(0, 9), hook + new Vector2(-5, 27), hook + new Vector2(5, 27), 0xe6bc78);
        }
        float flash = S(1 - MathF.Abs(t - .31f) / .18f);
        for (int i = 0; i < 12; i++)
        {
            float z = i * 2.4f, dist = (.09f + .35f * (1 - flash)) * width;
            var p = new Vector2(MathF.Cos(z) * dist, y * .52f + MathF.Sin(z) * dist);
            var dx = new Vector2(6, 0) * flash; var dy = new Vector2(0, 14) * flash;
            Tri(p - dx, p + dx, p - dy, 0xffdf99, flash); Tri(p - dx, p + dx, p + dy, 0xffdf99, flash);
        }
    }
}
