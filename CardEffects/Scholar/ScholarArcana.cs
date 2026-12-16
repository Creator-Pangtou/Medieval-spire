#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using StS2Mod.StS2ModCode.Animation;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
namespace MedievalSpire.CardEffects.ScholarArcana;
internal static class Entry
{
    static readonly ConditionalWeakTable<AttackCommand, Scene> Running = new();
    static bool Fast => SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
    // 攻击帧率和默认命中延迟由主模组直接配置。
    internal static void Initialize()
    {
        try
        {
            Scene.LoadOrb();

            GD.Print("[ScholarArcana] 0.5.1 ready");
        }
        catch (Exception e) { GD.PushWarning("[ScholarArcana] " + e); }
    }
    static Scene Begin(AttackCommand cmd, bool aoe)
    {
        if (Running.TryGetValue(cmd, out var scene)) return scene;
        var room = NCombatRoom.Instance;
        if (room == null) return null;
        scene = new Scene(aoe, Fast);
        Running.Add(cmd, scene);
        scene.Ink.TreeExiting += () => Running.Remove(cmd);
        room.CombatVfxContainer.AddChild(scene.Ink);
        scene.Ink.GlobalPosition = Vector2.Zero;
        scene.Run();
        return scene;
    }
    internal static void PrismHit(AttackCommand cmd)
    {
        try { if (cmd != null && Running.TryGetValue(cmd, out var scene)) scene.ResolvePrism(); }
        catch (Exception e) { GD.PushWarning("[ScholarArcana] prism " + e.Message); }
    }
    internal static void Pyroblast(AttackCommand cmd, List<Creature> targets)
    {
        if (cmd.ModelSource is not StS2Mod.ScholarCode.Cards.Pyroblast card) return;
        var scene = Begin(cmd, false);
        if (scene?.Prime(cmd.Attacker, targets[0]) != true) return;
        float bonus = MathF.Max(0, card.VisualBonus);
        scene.FireRadius = bonus <= 150f
            ? 58f + 100f * MathF.Sqrt(bonus / 150f)
            : 158f + 6f * ((bonus - 150f) / (bonus - 150f + 45f));
        cmd.WithHitFx(null, cmd.HitSfx, cmd.TmpHitSfx);
    }
    internal static void PrismaticMissile(AttackCommand cmd, List<Creature> targets)
    {
        if (Begin(cmd, false)?.Prime(cmd.Attacker, targets[0]) == true)
            cmd.WithHitFx(null, cmd.HitSfx, cmd.TmpHitSfx);
    }
    internal static void PrepareDetonation(AttackCommand cmd, List<Creature> targets)
        => Begin(cmd, true)?.Place(targets);
    internal static void MagicDetonation(AttackCommand cmd, List<Creature> targets)
        => Begin(cmd, true)?.Launch(cmd.Attacker, targets);
    internal static void MagicMissile(AttackCommand cmd, List<Creature> targets)
        => Begin(cmd, false)?.Launch(cmd.Attacker, targets);
    internal static void Hit(AttackCommand cmd)
    {
        try { if (cmd != null && Running.TryGetValue(cmd, out var scene)) scene.Impact(); }
        catch (Exception e) { GD.PushWarning("[ScholarArcana] hit " + e.Message); }
    }
}
sealed class Scene
{
    public readonly Node2D Ink = new() { Name = "ScholarArcana" };
    readonly bool aoe, fast;
    public int Wave;
    public float Time, Last;
    public Vector2 Center;
    public float Width;
    readonly List<Bolt> shots = new();
    sealed class Bolt
    {
        public Vector2 From, To;
        public float Lift, Start, Hit = -1;
        public Creature Target;
        public int Wave;
    }
    public Scene(bool area, bool quick) { aoe = area; fast = quick; }
    public void Run()
    {
        Ink.Draw += Draw;
        var tween = Ink.CreateTween().SetLoops();
        float prev = 0;
        tween.TweenMethod(Callable.From<float>(t =>
        {
            Time += t >= prev ? t - prev : 10 + t - prev; prev = t;
            if (Time - Last > (Wave == 0 ? 1.5f : fast ? .32f : .52f)) { Ink.QueueFree(); return; }
            shots.RemoveAll(b => Time - (b.Hit < 0 ? b.Start : b.Hit) > .56f);
            Ink.QueueRedraw();
        }), 0f, 10f, 10);
    }
    public void Place(List<Creature> targets)
    {
        if (Width > 0) return;
        float l = float.MaxValue, r = float.MinValue, top = float.MaxValue;
        foreach (var c in targets)
        {
            var node = NCombatRoom.Instance?.GetCreatureNode(c);
            if (!GodotObject.IsInstanceValid(node)) continue;
            var p = node.VfxSpawnPosition;
            l = MathF.Min(l, p.X); r = MathF.Max(r, p.X);
            top = MathF.Min(top, MathF.Min(node.GetTopOfHitbox().Y - 128, p.Y - 270));
        }
        if (l > r) return;
        var size = Ink.GetViewportRect().Size;
        Width = MathF.Min(Math.Clamp((r - l) * .52f + 122, 164, 440), size.X * .44f);
        float x = Math.Clamp((l + r) / 2, Width + 12, size.X - Width - 12);
        Center = new Vector2(x, MathF.Max(122 + Width * .16f, top));
    }
    static Vector2 Tip(int i)
    {
        if (i <= 6 || i >= 38) return new(337, 157);
        if (i <= 15) return new Vector2(337, 157).Lerp(new(425, 92), (i - 6) / 9f);
        if (i == 16) return new(704, 204);
        if (i <= 25) return new(795 - (i - 17) * 2, 335 - (i - 17) * 2);
        return i switch
        {
            26 => new(772, 292),
            27 => new(751, 231),
            28 => new(704, 178),
            29 => new(628, 146),
            30 => new(564, 127),
            31 => new(487, 127),
            32 => new(442, 125),
            33 => new(407, 131),
            34 => new(377, 138),
            35 => new(358, 146),
            _ => new(343, 151)
        };
    }
    static Vector2 Staff(Creature caster)
    {
        var node = NCombatRoom.Instance.GetCreatureNode(caster);
        var fallback = node.VfxSpawnPosition + new Vector2(85, -60);
        try
        {
            if (node.Visuals.GetNodeOrNull("%Visuals") is not Sprite2D sprite) return fallback;
            Vector2 tip = new(312, 105);
            foreach (var child in node.Visuals.GetChildren())
            {
                if (child is not StS2Mod.ScholarCode.Animation.ScholarSequenceAnimator animator) continue;
                if (animator.OrbPosition() is Vector2 orb) return sprite.ToGlobal(orb);
                if (animator.AttackFrame is int index) tip = Tip(index);
                break;
            }
            var rect = sprite.GetRect();
            if (sprite.FlipH) tip.X = 960 - tip.X;
            return sprite.ToGlobal(rect.Position + rect.Size * tip / new Vector2(960, 720));
        }
        catch { return fallback; }
    }
    public bool Launch(Creature attacker, List<Creature> targets)
    {
        if (aoe) Place(targets);
        var origin = aoe ? Center : Staff(attacker);
        int n = 0; Wave++; Last = Time;
        foreach (var c in targets)
        {
            var actor = NCombatRoom.Instance?.GetCreatureNode(c);
            if (!GodotObject.IsInstanceValid(actor)) continue;
            var p = actor.VfxSpawnPosition;
            var from = aoe ? origin + new Vector2(Math.Clamp((p.X - Center.X) * .44f, -Width * .68f, Width * .68f), 0) : origin;
            shots.Add(new Bolt { Target = c, Start = Time, From = from, To = p, Wave = Wave, Lift = aoe ? 0 : 62 + 28 * (Wave % 3) });
            n++;
        }
        return n > 0;
    }
    public void Impact()
    {
        Last = Time;
        foreach (var b in shots) if (b.Wave == Wave && b.Hit < 0)
            {
                var actor = NCombatRoom.Instance?.GetCreatureNode(b.Target);
                if (GodotObject.IsInstanceValid(actor)) b.To = actor.VfxSpawnPosition;
                b.Hit = Time;
            }
        Ink.QueueRedraw();
    }
    static float Sat(float t) => Math.Clamp(t, 0, 1);
    static Color Lilac(float a) => new(.74f, .69f, .87f, a);
    static Color Blue(float a) => new(.38f, .53f, .79f, a);
    static Color Violet(float a) => new(.48f, .37f, .71f, a);
    static Color Core(float a) => new(.92f, .90f, 1, a);
    // One crystal tracks the card's single target. Its flight ends at the real damage call.
    Creature prismOwner, prismTarget;
    float prismHit = -1, prismStart;
    float PrismDuration => fast ? AttackTiming.FastImpact : AttackTiming.Impact;
    Vector2 tip, goal;
    bool released;
    public bool Prime(Creature owner, Creature target)
    {
        var room = NCombatRoom.Instance;
        var actor = room?.GetCreatureNode(target);
        if (!GodotObject.IsInstanceValid(actor) || !GodotObject.IsInstanceValid(room.GetCreatureNode(owner))) return false;
        prismOwner = owner; prismTarget = target;
        tip = Staff(owner); goal = actor.VfxSpawnPosition;
        prismStart = Last = Time; prismHit = -1; released = false;
        return true;
    }
    public void ResolvePrism()
    {
        if (prismOwner == null || prismHit >= 0) return;
        var actor = NCombatRoom.Instance?.GetCreatureNode(prismTarget);
        if (GodotObject.IsInstanceValid(actor)) goal = actor.VfxSpawnPosition;
        prismHit = Last = Time; Wave = 1; Ink.QueueRedraw();
    }
    static readonly Color[] Spectrum = { new(.97f, .38f, .23f), new(1, .82f, .28f), new(.37f, .83f, .43f), new(.20f, .74f, .92f), new(.55f, .38f, .87f) };
    static Color Gold(float a) => new(1, .92f, .60f, a);
    void Tri(Vector2 p, Vector2 q, Vector2 r, Color c, Color d, Color e)
    {
        if (MathF.Abs((q - p).Cross(r - p)) < .02f) return;
        Ink.DrawPolygon(new[] { p, q, r }, new[] { c, d, e });
    }
    void Wake(Vector2 pos, float size, float f, float decay)
    {
        var axis = (goal - tip).Normalized();
        var side = new Vector2(-axis.Y, axis.X);
        float span = MathF.Min(530, (pos - tip).Length() + 15) * (1 - .52f * decay);
        if (span < 40) return;
        float a = (1 - decay) * (1 - decay);
        Vector2 P(float t, float y) => pos - axis * (span * t) + side * (y * size);
        for (int j = 0; j < 5; j++)
        {
            var c = Spectrum[j];
            float lane = (j - 2) * 13, end = .96f - .06f * MathF.Abs(j - 2) + .06f * MathF.Sin(j * 4.7f);
            float y = lane + 3 * MathF.Sin(9 * f + j * 2);
            var head = P(.025f, lane * .35f);
            var tail = P(end, y * 1.48f);
            for (int layer = 0; layer < 2; layer++)
            {
                float w = layer == 0 ? 23 : 8, alpha = a * (layer == 0 ? .19f : .87f);
                foreach (int sign in new[] { -1, 1 })
                {
                    Tri(head, P(.24f, y + sign * w), tail, Gold(alpha), new Color(c, alpha), new Color(c, 0));
                }
            }
            Tri(P(.09f, y * .74f), P(.29f, y + 3), P(end * .88f, y * 1.36f), Core(.88f * a), new Color(c, .92f * a), new Color(c, 0));
        }
        Tri(P(0, -10), P(.22f, 13), P(1, 0), Core(a), Gold(.93f * a), Gold(0));
        Tri(P(0, 9), P(.16f, -13), P(.89f, 0), Gold(a), Core(.86f * a), Core(0));
        // Thin parallel glints peel away from the edges.
        for (int i = 0; i < 24; i++)
        {
            float t = (i * .618034f + f * .66f) % 1;
            float y = (i % 2 == 0 ? 1 : -1) * (24 + (i * 17 % 39) + t * 11);
            float b = a * 4 * t * (1 - t);
            var c = Spectrum[i % 5];
            float x = .08f + t * .72f;
            Tri(P(x, y), P(x + .034f, y + 1.5f + i % 3), P(x + .09f + .04f * (i % 4), y), Core(b), new Color(c, b), new Color(c, 0));
            if (i % 6 == 0) Star(P(x, y), 5, b * .8f);
        }
    }
    public float FireRadius;
    static Color Ember(float a) => new(.92f, .19f, .045f, a);
    static Color Flame(float a) => new(1, .51f, .07f, a);
    static Color Hot(float a) => new(1, .94f, .64f, a);
    void Fireball()
    {
        float elapsed = Time - prismStart, wind = PrismDuration * .55f, duration = PrismDuration - wind;
        float clock = elapsed * (fast ? 1.75f : 1);
        if (prismHit >= 0) { Detonate((Time - prismHit) * (fast ? 1.75f : 1)); return; }
        if (!released)
        {
            var room = NCombatRoom.Instance;
            if (GodotObject.IsInstanceValid(room?.GetCreatureNode(prismOwner))) tip = Staff(prismOwner);
            var target = room?.GetCreatureNode(prismTarget);
            if (GodotObject.IsInstanceValid(target)) goal = target.VfxSpawnPosition;
            released = elapsed >= wind;
        }
        float s = Sat(elapsed / wind), f = Math.Clamp((elapsed - wind) / duration, 0, .99f);
        var axis = (goal - tip).Normalized();
        if (axis.Length() < .1f) return;
        Vector2 side = new(-axis.Y, axis.X);
        var p = tip.Lerp(goal, f);
        float r = FireRadius * (.09f + .91f * s * s * (3 - 2 * s));
        Vector2 Dir(float z) => axis * MathF.Cos(z) + side * MathF.Sin(z);
        for (int j = 9; j > 0; j--) Ink.DrawCircle(p, r * (1 + j * .115f), Ember(.036f));
        if (!released)
        {
            for (int j = 0; j < 19; j++)
            {
                float u = (s * 1.8f + j * .618f) % 1;
                float z = j * 2.4f + u * 1.3f;
                var q = p + Dir(z) * (r + FireRadius * (1 - u) * 1.1f);
                Ink.DrawLine(q, q + Dir(z - .19f) * ((1 - u) * 24), Flame(s * u), 3, true);
                Ink.DrawCircle(q, 1 + u * 2, Hot(s * u));
            }
        }
        float length = MathF.Min((p - tip).Length(), r * 4.2f);
        for (int j = 0; j < 31; j++)
        {
            float z = j * 2.4f, phase = clock * 18 + j * 8;
            var d = Dir(z); var tangent = Dir(z + MathF.PI * .5f);
            var root = p + d * r * .82f;
            float lean = .46f - .38f * MathF.Cos(z) + .15f * MathF.Sin(phase);
            var end = p + d * r * (1.08f + .14f * MathF.Sin(phase)) - axis * (lean * length);
            var curl = root.Lerp(end, .47f) + tangent * (r * .17f * MathF.Sin(phase * .71f));
            var base1 = root + tangent * (r * .31f);
            var base2 = root - tangent * (r * .31f);
            Tri(base1, base2, curl, Ember(.96f), Flame(.93f), Ember(.78f));
            Tri(base1, curl, end, Flame(.93f), Ember(.87f), Ember(0));
            Tri(base2, curl, end, Flame(1), Flame(.66f), Ember(0));
            if (j % 3 == 0) Tri(root, curl, end, Hot(1), Flame(.74f), Flame(0));
        }
        if (released) for (int j = 0; j < 28; j++)
            {
                float u = (j * .618f + f * .83f) % 1;
                float y = (j % 2 == 0 ? 1 : -1) * (.78f + .52f * MathF.Sin(j * 13) + .33f * u);
                var q = p + side * (r * y) - axis * (length * u);
                Ink.DrawLine(q, q - axis * (r * .46f * (1 - u)), j % 3 == 0 ? Hot(1 - u) : Flame(1 - u), 1 + j % 4, true);
            }
        // Nested flame fronts surround an incandescent core.
        Ink.DrawCircle(p, r * .997f, new Color(.81f, .095f, .022f));
        for (int layer = 0; layer < 3; layer++)
        {
            var center = p + axis * (r * (.04f + .082f * layer));
            float scale = r * (.94f - .228f * layer);
            Vector2 Edge(int j)
            {
                float z = j * Mathf.Tau / 36;
                float rip = .048f * MathF.Sin(z * 5 - clock * 15 + layer) + .052f * MathF.Sin(z * 9 + clock * 9);
                return center + Dir(z) * scale * (1 + rip);
            }
            for (int j = 0; j < 36; j++)
            {
                Color rim = layer == 0 ? Ember(1) : layer == 1 ? Flame(1) : Hot(1);
                Tri(center, Edge(j), Edge(j + 1), layer == 0 ? Flame(1) : Hot(1), rim, rim);
            }
        }
        for (int j = 0; j < 10; j++)
        {
            float z = clock * (j % 2 == 0 ? 3 : -3) + j * 2.4f;
            float radius = r * (.49f + .05f * j);
            Ink.DrawArc(p, radius, z, z + .42f + .28f * MathF.Sin(j * 7), 16, j % 2 == 0 ? Hot(.83f) : Flame(.85f), r * .045f, true);
        }
    }
    void Detonate(float age)
    {
        float t = Sat(age / .49f), a = 1 - t;
        if (a <= 0) return;
        float expand = 1 - a * a * a;
        float r = FireRadius;
        var p = goal;
        for (int j = 6; j > 0; j--) Ink.DrawCircle(p, r * (.86f + expand + j * .17f), Ember(.115f * a));
        for (int j = 0; j < 17; j++)
        {
            float z = j * 2.4f;
            var d = Vector2.FromAngle(z);
            float size = r * a * (.43f + .23f * MathF.Sin(j * 7));
            var q = p + d * (r * (.56f + expand * (.7f + .32f * MathF.Sin(j * 3)))) + Vector2.Up * (r * t * .62f);
            Ink.DrawCircle(q, size, new Color(.24f, .075f, .08f, .56f * a));
            Ink.DrawCircle(q, size * .76f, Ember(a * a));
            Ink.DrawCircle(q, size * .52f, Flame(a * a));
        }
        for (int j = 0; j < 38; j++)
        {
            var d = Vector2.FromAngle(j * 2.4f);
            var v = new Vector2(-d.Y, d.X);
            var q = p + d * (r * (.58f + expand * (1.38f + .83f * MathF.Sin(j * 13)))) - Vector2.Up * (r * t * t * .69f);
            var tail = q - d * r * a * (.45f + .13f * (j % 4));
            Tri(q, tail + v * r * .079f * a, tail - v * r * .079f * a, Hot(a), Flame(0), Ember(.18f * a));
            Ink.DrawCircle(q, 1 + 3 * a, Flame(a));
        }
        for (int j = 0; j < 7; j++)
        {
            float z = j * Mathf.Tau / 7;
            Ink.DrawArc(p, r * (.75f + expand * 1.24f), z, z + .69f, 20, Flame(a * a), 8 * a, true);
        }
        Ink.DrawCircle(p, r * a * 1.2f, Flame(a));
        Ink.DrawCircle(p, r * a * a, Hot(a));
        Star(p, r * 1.8f * a * a, a);
    }
    void Prism()
    {
        float elapsed = Time - prismStart, wind = PrismDuration * .55f, flight = PrismDuration - wind;
        if (prismHit >= 0)
        {
            float age = (Time - prismHit) * (fast ? 1.6f : 1);
            if (released && age < .115f) Wake(goal, 1, 1, age / .115f);
            Shatter(goal, age); return;
        }
        if (!released)
        {
            if (GodotObject.IsInstanceValid(NCombatRoom.Instance?.GetCreatureNode(prismOwner))) tip = Staff(prismOwner);
            if (GodotObject.IsInstanceValid(NCombatRoom.Instance?.GetCreatureNode(prismTarget))) goal = NCombatRoom.Instance.GetCreatureNode(prismTarget).VfxSpawnPosition;
            released = elapsed >= wind;
        }
        float s = Sat(elapsed / wind), f = Math.Clamp((elapsed - wind) / flight, 0, .984f);
        if (s < 1)
        {
            for (int j = 0; j < 5; j++)
            {
                float z = j * Mathf.Tau / 5 + s * 2.15f;
                Vector2 q = tip + Vector2.FromAngle(z) * (64 - 60 * s);
                Ink.DrawLine(q, q + Vector2.FromAngle(z - .63f) * (9 + 19 * (1 - s)), new Color(Spectrum[j], s * .67f), 3, true);
                Ink.DrawCircle(q, 7, new Color(Spectrum[j], s * .36f));
                Ink.DrawCircle(q, 3.2f, new Color(Spectrum[j], s));
            }
            Ink.DrawCircle(tip, 27 * s, Gold(.16f * s));
            if (s > 0) Star(tip, 26 * s, s);
            return;
        }
        Vector2 pos = tip.Lerp(goal, f);
        Vector2 axis = (goal - tip).Normalized();
        if (axis.Length() < .1f) return;
        Vector2 normal = new(-axis.Y, axis.X);
        float size = .44f + .56f * Sat(f * 6);
        Vector2 Pt(float x, float y) => pos + (axis * x + normal * y) * size;
        for (int i = 7; i > 0; i--) Ink.DrawCircle(pos, (32 + i * 8) * size, Gold(.035f));
        Wake(pos, size, f, 0);
        void Hoop(bool front)
        {
            for (int j = 0; j < 24; j++)
            {
                float z = j * Mathf.Tau / 24;
                if ((MathF.Cos(z + .131f) > 0) != front) continue;
                Vector2 Ring(float t) => Pt(8 + 21 * MathF.Cos(t) + 10 * MathF.Sin(t), 64 * MathF.Sin(t));
                var a = Ring(z); var b = Ring(z + Mathf.Tau / 24);
                if ((j + (int)(elapsed * 30)) % 12 == 0) continue;
                Ink.DrawLine(a, b, Gold(.93f), 5 * size, true);
                Ink.DrawLine(a, b, front ? new Color(.99f, .45f, .26f, .96f) : Gold(.87f), 2.6f * size, true);
            }
        }
        Hoop(false);
        Vector2 nose = Pt(82, 0), up = Pt(3, -37), down = Pt(3, 37), back = Pt(-76, 0), mid = Pt(12, 1);
        Tri(nose, up, mid, Core(1), Spectrum[1], Gold(1));
        Tri(nose, mid, down, Core(1), Gold(1), new Color(.98f, .59f, .22f));
        Tri(mid, up, back, Spectrum[0], Spectrum[2], Spectrum[3]);
        Tri(mid, back, down, new Color(.12f, .12f, .25f), Spectrum[3], Spectrum[4]);
        Tri(Pt(2, 7), Pt(-44, 7), Pt(-8, 26), Spectrum[0], Spectrum[3], Spectrum[4]);
        Tri(Pt(15, -6), Pt(-13, -24), Pt(-86, -4), Spectrum[1], Spectrum[2], Spectrum[3]);
        foreach (var v in new[] { up, down, mid })
        {
            Ink.DrawLine(nose, v, Gold(.97f), 3 * size, true);
            Ink.DrawLine(v, back, Gold(.91f), 2.5f * size, true);
        }
        Hoop(true); Star(nose, 13 * size, .85f);
    }
    void Shatter(Vector2 pos, float age)
    {
        float k = Sat(age / .37f), a = 1 - k;
        if (a <= 0) return;
        float r = 10 + 102 * (1 - a * a * a);
        Ink.DrawCircle(pos, 64 * a, Gold(.22f * a));
        for (int j = 0; j < 20; j++)
        {
            float z = j * 2.4f;
            var d = Vector2.FromAngle(z);
            var v = new Vector2(-d.Y, d.X);
            var c = Spectrum[j % 5];
            var p = pos + d * r * (1 + .34f * MathF.Sin(j * 9.1f)) + Vector2.Up * (-k * k * 32);
            Tri(p, p - d * (47 * a) + v * (6 * a), p - d * (62 * a) - v * (4 * a), Core(a), new Color(c, a), new Color(c, 0));
            if (j % 4 == 0) Ink.DrawArc(pos, r, z, z + .85f, 21, new Color(c, .72f * a), 3 * a, true);
        }
        Star(pos, 76 * a, a);
    }

    void Draw()
    {
        if (FireRadius > 0) { Fireball(); return; }
        if (prismOwner != null) { Prism(); return; }
        float rate = fast ? 1.5f : 1;
        if (aoe && Width > 0)
        {
            float age = (Time - Last) * rate;
            float a = Sat(Time * rate / .105f) * (Wave == 0 ? 1 : Sat((.46f - age) / .24f));
            Sigil(Time * rate, a, Wave == 0 ? 0 : Sat(1 - age / .16f));
        }
        foreach (var b in shots)
        {
            float hit = b.Hit < 0 ? -1 : (Time - b.Hit) * rate;
            float u = hit >= 0 ? 1 : MathF.Min(.98f, (Time - b.Start) * rate / .15f);
            if (hit > .31f) continue;
            Vector2 At(float t) => b.From.Lerp(b.To, t) + Vector2.Up * (4 * b.Lift * t * (1 - t));
            var p = At(u);
            float fade = hit < 0 ? 1 : Sat(1 - hit / .105f);
            if (fade > 0)
            {

                var tangent = b.To - b.From + Vector2.Up * (4 * b.Lift * (1 - 2 * u));
                Orb(p, fade, tangent.Angle(), (p - b.From).Length(), Time * rate + b.Wave * .73f);
            }
            if (hit >= 0)
            {
                float f = hit / .31f, a = 1 - f, r = 12 + 67 * (1 - a * a * a);
                Ink.DrawCircle(p, 43 * a, Violet(.25f * a));
                Ink.DrawArc(p, r, 0, Mathf.Tau, 60, Blue(.36f * a), 1 + 2 * a, true);
                for (int j = 0; j < 13; j++)
                {
                    var d = Vector2.FromAngle(j * 2.4f + b.Wave * .6f);
                    var tip = p + d * (r * (.72f + .52f * MathF.Sin(j * 9.3f)));
                    Ink.DrawLine(tip, tip - d * (a * 28), Violet(.8f * a), 1 + 6 * a, true);
                    Ink.DrawLine(tip, tip - d * (a * 20), Core(a), .6f + 2 * a, true);
                    Ink.DrawCircle(tip, 2.5f * a, Lilac(a));
                }
                Ink.DrawCircle(p, 21 * a, Core(.35f * a));
            }
        }
    }
    void Star(Vector2 p, float radius, float a)
    {
        var v = Vector2.Up * radius;
        var h = new Vector2(radius * .61f, 0);
        Ink.DrawLine(p - v, p + v, Core(a), 1.8f, true);
        Ink.DrawLine(p - h, p + h, Core(a), 1.5f, true);
        Ink.DrawCircle(p, radius * .13f, Core(a));
    }
    static Texture2D mist;
    public static void LoadOrb()
    {
        using var input = typeof(Scene).Assembly.GetManifestResourceStream("MedievalSpire.CardEffects.mist.png");
        using var buf = new System.IO.MemoryStream();
        input.CopyTo(buf);
        using var image = new Image();
        if (image.LoadPngFromBuffer(buf.ToArray()) != Error.Ok || image.GetWidth() != 340 || image.GetHeight() != 180)
            throw new InvalidOperationException("Missing orb texture");
        mist = ImageTexture.CreateFromImage(image);
    }
    void Orb(Vector2 p, float a, float angle, float distance, float time)
    {
        float k = (.72f + .28f * a) * (1 + .025f * MathF.Sin(time * 24));
        Ink.DrawSetTransform(p, angle, new Vector2(k, k));
        // Let the wake grow out of the orb, without projecting it behind the staff.
        float cut = MathF.Max(0, 172 - distance / k);
        Ink.DrawTextureRectRegion(mist, new Rect2(cut - 247.5f, -90, 340 - cut, 180),
            new Rect2(cut, 0, 340 - cut, 180), new Color(1, 1, 1, a));
        Ink.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    void Sigil(float t, float a, float pulse)
    {
        if (a <= 0) return;
        float radius = Width * (.72f + .28f * a + .025f * pulse);
        Vector2 P(float z, float k) => Center + new Vector2(MathF.Cos(z) * radius, MathF.Sin(z) * radius * .27f) * k;
        void Edge(Vector2 x, Vector2 y, Color c, float w)
        {
            Ink.DrawLine(x, y, c, w, true);
        }
        for (int j = 0; j < 96; j++)
        {
            float z = j * Mathf.Tau / 96, step = Mathf.Tau / 96;
            Edge(P(z, .95f), P(z + step, .95f), Violet(.22f * a), 14 + 6 * pulse);
            Edge(P(z, 1), P(z + step, 1), Blue(a), 2.5f);
            Edge(P(z, .95f), P(z + step, .95f), Lilac(a), 1.4f);
            Edge(P(z, .76f), P(z + step, .76f), Blue(.93f * a), 2);
            Edge(P(z, .40f), P(z + step, .40f), Lilac(a), 1.7f);
            if (j % 2 == 0) Edge(P(z - t * .53f, .81f), P(z - t * .53f, j % 6 == 0 ? .93f : .87f), Lilac(a), 1.8f);
        }
        for (int j = 0; j < 8; j++)
        {
            float z = j * Mathf.Tau / 8 + t * .72f;
            Edge(P(z, .76f), P(z + Mathf.Tau * 3 / 8, .76f), Violet(a), 4);
            Edge(P(z, .76f), P(z + Mathf.Tau * 3 / 8, .76f), Lilac(a), 1.25f);
            var q = P(z, 1);
            Ink.DrawCircle(q, 7, Blue(.38f * a)); Star(q, 10 + 8 * pulse, a);
            Edge(P(z - .045f, .83f), P(z, .94f), Core(.83f * a), 1.5f);
            Edge(P(z, .94f), P(z + .045f, .83f), Core(.83f * a), 1.5f);
        }
        for (int j = 0; j < 28; j++)
        {
            float z = j * 2.4f + t * .35f, f = (j * .618f + t * .9f) % 1;
            var p = P(z, .78f) + Vector2.Up * f * 61;
            Ink.DrawCircle(p, 1.8f, Blue(a * (1 - f)));
        }
        Ink.DrawCircle(Center, 34 + 18 * pulse, Violet(.3f * a));
        Star(Center, 21 + 21 * pulse, a);
    }
}
