#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using StS2Mod.BardCode.Cards;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Models;
namespace MedievalSpire.CardEffects.BardCoda;
internal static class Entry
{
    static readonly ConditionalWeakTable<object, Score> Active = new();
    static bool Fast => SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
    static Score Get(object card, Creature caster)
    {
        if (Active.TryGetValue(card, out var old)) return old;
        var room = NCombatRoom.Instance;
        var actor = room?.GetCreatureNode(caster);
        if (!GodotObject.IsInstanceValid(actor)) return null;
        var s = new Score(actor.VfxSpawnPosition, Fast) { SoundWave = card is SoundWave, Player = caster, Accent = card is Accent };
        room.CombatVfxContainer.AddChild(s.Ink);
        s.Ink.GlobalPosition = Vector2.Zero;
        s.Ink.TreeExiting += () => Active.Remove(card);
        Active.Add(card, s); s.Start(); return s;
    }
    internal static void Toll()
    {
        if (!Bootstrap.Enabled) return;
        try { new GreatBell().Play(Fast); }
        catch (Exception e) { GD.PushWarning("[BardCoda] bell " + e.Message); }
    }
    internal static void Play(AttackCommand cmd, List<Creature> targets)
    {
        try
        {
            var s = Get(cmd.ModelSource, cmd.Attacker);
            if (s != null && s.Launch(targets) && cmd.HitVfx == "vfx/vfx_attack_slash") cmd.WithHitFx(null, cmd.HitSfx, cmd.TmpHitSfx);
        }
        catch (Exception e) { GD.PushWarning("[BardCoda] " + e.Message); }
    }
    internal static void Hit(AttackCommand cmd)
    {
        if (cmd?.ModelSource != null && Active.TryGetValue(cmd.ModelSource, out var s)) s.Impact();
    }
    internal static void Finale(CardModel card)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (card is FinalNote or Accent)
                Get(card, card.Owner.Creature)?.Resolve();
        }
        catch (Exception e) { GD.PushWarning("[BardCoda] " + e.Message); }
    }
}
sealed class Score
{
    public readonly Node2D Ink = new() { Name = "BardCoda" };
    readonly Vector2 bard;
    readonly float speed;
    readonly List<Beat> beats = new();
    sealed class Beat { public Vector2 end; public int index; public float begin, hit = -1; }
    float t, last, final = -1, span, dy;
    int wave;
    public Score(Vector2 pos, bool quick) { bard = pos; speed = quick ? 2 : 1; }
    public void Start()
    {
        Ink.Draw += Draw;
        float prev = 0;
        Ink.CreateTween().SetLoops().TweenMethod(Callable.From<float>(x =>
        {
            t += (x < prev ? 10 + x - prev : x - prev) * speed; prev = x;
            if (t - last > (final >= 0 ? .85f : 1.35f)) { Ink.QueueFree(); return; }
            Ink.QueueRedraw();
        }), 0f, 10f, 10);
    }
    public bool Launch(List<Creature> targets)
    {
        last = t; wave++;
        int before = beats.Count;
        foreach (var target in targets)
        {
            var actor = NCombatRoom.Instance?.GetCreatureNode(target);
            if (!GodotObject.IsInstanceValid(actor)) continue;
            var end = actor.VfxSpawnPosition;
            if (MathF.Abs(end.X - bard.X) > MathF.Abs(span)) { span = end.X - bard.X; dy = end.Y - bard.Y; }
            beats.Add(new Beat { end = end, index = wave, begin = t });
        }
        return beats.Count > before;
    }
    public void Impact() { last = t; foreach (var b in beats) if (b.hit < 0) b.hit = t; }
    public void Resolve() { final = last = t; }
    static float S(float x) => Math.Clamp(x, 0, 1);
    static float Sin(float x) => MathF.Sin(x);
    static Color Hue(bool purple, float a) => purple ? new(.75f, .39f, 1, a) : new(1, .68f, .24f, a);
    static Color Light(bool purple, float a) => purple ? new(.96f, .84f, 1, a) : new(1, .95f, .71f, a);
    void L(Vector2 a, Vector2 b, float w, Color c) => Ink.DrawLine(a, b, c, w, true);
    void Spark(Vector2 p, float r, bool violet, float alpha)
    {
        var u = Vector2.Up * r; var v = new Vector2(.54f * r, 0);
        L(p - u, p + u, 2, Light(violet, alpha)); L(p - v, p + v, 2, Light(violet, alpha));
        Ink.DrawCircle(p, r * .25f, Hue(violet, .5f * alpha));
    }
    void Note(Vector2 p, float size, bool violet, float a, int flags)
    {
        var x = new Vector2(.98f, -.19f) * size; var y = new Vector2(.19f, .98f) * size;
        var head = p - x * 4 + y * 2; var cap = p + x * 8 - y * 42;
        Ink.DrawCircle(p, 23 * size, Hue(violet, .12f * a));
        L(head, p + x * 4 - y * 2, 19 * size, new Color(.14f, .06f, .16f, a * .81f));
        L(head, p + x * 4 - y * 2, 14 * size, Hue(violet, a));
        L(head - y * 2, p + x * 3 - y * 4, 6 * size, Light(violet, a));
        L(p + x * 8, cap, 4 * size, Light(violet, a));
        for (int j = 0; j < flags; j++)
        {
            var q = cap + y * (j * 12); var prev = q;
            for (int i = 1; i <= 8; i++)
            {
                float f = i / 8f; var r = q + x * (15 * Sin(f * 2.55f)) + y * (24 * f);
                L(prev, r, (7 - 5 * f) * size, i < 4 ? Light(violet, a) : Hue(violet, a)); prev = r;
            }
        }
    }
    Vector2 Spine(float u)
    {
        float length = span + MathF.Sign(span) * 58;
        return bard + new Vector2(length * u, dy * u + Sin(u * MathF.PI) * (-56 + 46 * Sin(u * 6.4f - t * 4)));
    }
    public bool Accent;
    static Color Sun(float a) => new(1, .79f, .16f, a);
    static Color Ivory(float a) => new(1, .98f, .76f, a);
    static Color Sea(float a) => new(.13f, .54f, .60f, a);
    static Color Ice(float a) => new(.43f, .92f, .9f, a);
    static Color Black(float a) => new(.025f, .034f, .072f, a);
    void T(Vector2 x, Vector2 y, Vector2 z, Color color)
    {
        if (color.A > .001f && MathF.Abs((y - x).Cross(z - x)) > .03f)
            Ink.DrawPolygon(new[] { x, y, z }, new[] { color });
    }
    void Q(Vector2 x, Vector2 y, Vector2 z, Vector2 w, Color c)
    {
        T(x, y, z, c); T(z, w, x, c);
    }
    void Halo(Vector2 center, float r, float a, float spin)
    {
        if (a <= 0) return;
        Vector2 E(float z, float s) => center + new Vector2(MathF.Cos(z) * r * s, Sin(z) * r * .185f * s);
        for (int j = 0; j < 36; j++)
        {
            float z = spin + j * Mathf.Tau / 36, e = z + .177f;
            float width = .18f + .091f * Sin(z * 2 - spin * 3);
            Q(E(z, 1), E(e, 1), E(e, 1 - width), E(z, 1 - width), j % 18 < 8 ? Sun(a) : Sea(a));
            if (j % 9 < 6) L(E(z, 1), E(e, 1), 1.6f, Ivory(a));
        }
        for (int k = 0; k < 2; k++)
        {
            float z = spin + k * MathF.PI;
            T(E(z, .83f), E(z + .24f, 1), E(z, 1.43f) + Vector2.Up * (r * .29f), Sun(a));
        }
    }
    void DoubleNote(Vector2 center, float scale, float a)
    {
        Vector2 P(float x, float y) => center + new Vector2(x, y) * scale;
        // Two faceted note heads joined by a rising beam.
        Q(P(-22, -21), P(31, -67), P(25, -23), P(-22, -8), Black(a));
        T(P(-22, -21), P(32, -70), P(22, -47), Ice(a));
        T(P(-19, -13), P(17, -38), P(16, -26), Sea(a));
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -23 : 21, y = i == 0 ? 32 : 42, b = i == 0 ? -21 : -56, w = i == 0 ? 5 : 11;
            Q(P(x, b), P(x + w, b - 8), P(x + w - 3, y), P(x - 2, y), Black(a));
            T(P(x + w, b - 8), P(x + w - 3, y), P(x + 1, y - 6), Sea(a));
            L(P(x + w, b - 8), P(x + w - 3, y), 2 * scale, Ice(a));
            var o = P(x - 6, y);
            Vector2 H(int j, float s)
            {
                float z = j * Mathf.Tau / 10;
                return o + new Vector2(MathF.Cos(z), Sin(z)) * (s * scale * (i == 0 ? 11 : 17));
            }
            for (int j = 0; j < 10; j++)
            {
                T(o, H(j, 1), H(j + 1, 1), Black(a));
                if (j >= 5 || j == 0) Q(H(j, 1), H(j + 1, 1), H(j + 1, .61f), H(j, .61f), j == 6 ? Ice(a) : Sea(a));
            }
            T(H(5, 1), H(7, 1), H(7, 1) + Vector2.Up * (16 * scale), Ivory(a));
            T(H(6, .83f), H(8, .86f), H(7, .5f), Sun(a));
        }
    }
    void AccentDraw()
    {
        if (beats.Count > 0)
        {
            var beat = beats[beats.Count - 1];
            var target = beat.end;
            float h = beat.hit < 0 ? -1 : t - beat.hit;
            float f = h < 0 ? S((t - beat.begin) / .15f) : 1;
            float alpha = h < 0 ? 1 : S((.38f - h) / .22f);
            var floor = target + new Vector2(0, 96);
            var note = target + Vector2.Up * (80 + MathF.Min(305, MathF.Max(80, target.Y - 110)) * (1 - f * f) + MathF.Max(0, h) * 96);
            if (alpha > 0)
            {
                var bottom = h < 0 ? note + new Vector2(0, 52) : floor;
                float w = (26 + 20 * f + 16 * Sin(S(h / .19f) * MathF.PI)) * alpha;
                Vector2 B(float x, float u) => new(bottom.X + x * w, -12 + (bottom.Y + 12) * u);
                Q(B(-1.06f, 0), B(1.06f, 0), B(1.06f, 1), B(-1.06f, 1), Sun(alpha * .87f));
                Q(B(-.95f, 0), B(.91f, 0), B(.98f, 1), B(-.89f, 1), new Color(1, .96f, .52f, .89f * alpha));
                T(B(-.55f, 0), B(-.23f, 0), B(-.38f, .93f), Black(alpha));
                T(B(.18f, 0), B(.57f, 0), B(.48f, .92f), Ivory(alpha));
                T(B(-1, 1), B(-1, .61f), B(-1.36f, .91f), Sun(alpha));
                Halo(note + Vector2.Up * 77, (70 + 42 * f + MathF.Max(0, h) * 112), alpha, t * 5 + .25f);
            }
            if (h >= 0 && h < .47f)
            {
                float k = S(h / .47f), a = S((1 - k) * 1.65f), reach = .53f + .55f * (1 - MathF.Pow(1 - S(k * 3), 3));
                for (int j = 0; j < 13; j++)
                {
                    float z = -3.04f + j * .244f;
                    var d = Vector2.FromAngle(z); var side = new Vector2(-d.Y, d.X);
                    float len = (j >= 5 && j <= 7 ? 78 + 12 * Sin(j * 8.1f) : 155 + 80 * Sin(j * 8.1f) + 28 * MathF.Abs(d.X)) * reach;
                    var basePt = floor + d * (k * k * len * .81f);
                    var tip = floor + d * len;
                    var elbow = basePt.Lerp(tip, .42f) + side * (17 * a);
                    var left = basePt - side * (33 * a);
                    T(left, tip, elbow, Black(a)); T(left + side * 6, tip, elbow, Sea(a));
                    T(basePt, elbow, basePt + side * (39 * a), Sea(a));
                    T(basePt, tip.Lerp(elbow, .27f), elbow, Sun(a));
                    T(basePt, elbow, basePt + side * (10 * a), Ivory(a));
                    var chip = tip + d * (28 + 76 * k);
                    T(chip, chip - side * (7 * a) - d * 13, chip - d * 31, Sea(a));
                    T(chip, chip + side * (5 * a) - d * 17, chip - d * 31, Sun(a));
                }
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var q = floor + new Vector2(sign * 210 * reach, 5);
                    T(floor + Vector2.Up * 29 * a, q, floor - Vector2.Up * 23 * a, Sea(a));
                    T(floor + Vector2.Up * 16 * a, q, floor - Vector2.Up * 5 * a, Sun(a));
                }
                Spark(floor, 53 * a, false, a);
            }
            if (alpha > 0) DoubleNote(note, (.72f + .51f * f) * (.75f + .25f * alpha), alpha);
        }
        if (final >= 0)
        {
            float k = S((t - final) / .53f), a = S(7 * k) * S((1 - k) * 3);
            if (a <= 0) return;
            var p = bard + Vector2.Up * (178 * k - 42);
            Halo(p, 85 + 27 * k, a, k * 3);
            for (int i = -2; i <= 2; i++)
            {
                var q = p + new Vector2(i * 35, -24 - 30 * Sin(i * 4 + k * 4));
                Spark(q, (i == 0 ? 33 : 14) * a, false, a);
            }
        }
    }
    public bool SoundWave;
    public Creature Player;
    readonly Vector2[] contour = new Vector2[257];
    internal static Vector2 SoundHole(Creature player, Vector2 fallback)
    {
        var actor = NCombatRoom.Instance?.GetCreatureNode(player);
        if (GodotObject.IsInstanceValid(actor) && actor.Visuals?.GetNodeOrNull("%Visuals") is Sprite2D sprite)
        {
            foreach (var child in actor.Visuals.GetChildren())
            {
                if (child is StS2Mod.BardCode.Animation.BardSequenceAnimator animator &&
                    animator.SoundHolePosition() is Vector2 hole) return sprite.ToGlobal(hole);
            }
            var rect = sprite.GetRect();
            // Sound hole on the 720 x 960 attack frames.
            return sprite.ToGlobal(rect.Position + rect.Size * new Vector2(sprite.FlipH ? 1 - 416f / 720 : 416f / 720, 430f / 960));
        }
        return fallback;
    }
    void Ripple(Beat beat, Vector2 source)
    {
        float elapsed = t - beat.begin;
        float age = beat.hit < 0 ? 0 : t - beat.hit;
        if (age >= .66f) return;
        var delta = beat.end - source;
        float distance = delta.Length();
        if (distance < 1) return;
        var axis = delta / distance; float dir = delta.X >= 0 ? 1 : -1;
        var normal = Vector2.Down;
        float phase = beat.index % 2 == 1 ? 1 : -1;
        float travel = beat.hit < 0 ? S(elapsed / .15f) : 1;
        float decay = S(age / .66f), swell = 1 - MathF.Pow(1 - decay, 3);
        float a = S(1.25f - 1.25f * decay);
        float ratio = Math.Clamp(184f / distance, .16f, .32f);
        float major = new Vector2(delta.X, delta.Y / ratio).Length();
        float radius = MathF.Min(18, major) * (1 - travel) + major * travel + (106 + distance * .095f) * swell;
        float depth = radius * ratio;
        float twist = phase * (elapsed * 1.1f + .48f);
        Vector2 Point(float z, float inset = 0) => source + new Vector2((radius - inset) * MathF.Cos(z), (depth - inset * ratio) * Sin(z));
        for (int i = 0; i < 256; i++) contour[i] = Point(i * Mathf.Tau / 256);
        contour[256] = contour[0];
        float width = MathF.Min(1, radius / 125) * (1 - .42f * decay);
        Ink.DrawPolyline(contour, new Color(.91f, .5f, .075f, .17f * a), 21 * width, true);
        Ink.DrawPolyline(contour, new Color(.73f, .39f, .065f, .93f * a), 10 * width, true);
        Ink.DrawPolyline(contour, Sun(.95f * a), 5.8f * width, true);
        Ink.DrawPolyline(contour, Ivory(.93f * a), 2.1f * width, true);
        for (int j = 0; j < 9; j++)
        {
            float z = j * Mathf.Tau / 9 + twist * .58f;
            float alpha = a * S((radius - 30 - j * 5) / 82) * (.81f + .18f * Sin(z));
            if (alpha < .01f) continue;
            var p = Point(z, 4) - normal * (9 + 6 * Sin(t * 12 + j * 4) + decay * 46);
            Note(p, .54f + .19f * (1 + Sin(z)), false, alpha, 1);
            if (j % 2 == 0) Spark(Point(z + .18f), 7, false, alpha);
        }
        if (elapsed < .24f)
        {
            float g = 1 - elapsed / .24f;
            for (int i = -1; i <= 1; i++)
            {
                var v = new Vector2(9 * dir, -38);
                var p = source + axis * (i * 9);
                L(p - v, p + v, 2.5f, Ivory(g));
            }
            Spark(source, 31 * g, false, g);
        }
        if (beat.hit < 0 || age > .29f) return;
        float fade = 1 - age / .29f;
        var hit = beat.end;
        for (int j = 0; j < 9; j++)
        {
            var d = Vector2.FromAngle(j * 2.4f + phase * .7f);
            var side = new Vector2(-d.Y, d.X);
            var p = hit + d * (16 + (1 - fade * fade) * (59 + 24 * Sin(j * 7)));
            T(p + side * 5 * fade, p - side * 5 * fade, p + d * 43 * fade, Sun(fade));
            if (j % 3 == 0) Spark(p, 12 * fade, false, fade);
        }
        Spark(hit, 59 * fade, false, fade);
        Note(hit + Vector2.Up * (49 * (1 - fade)), 1.12f, false, fade, 1);
    }
    void Draw()
    {
        if (SoundWave) { var origin = SoundHole(Player, bard); foreach (var beat in beats) Ripple(beat, origin); return; }
        if (Accent) { AccentDraw(); return; }
        float age = final < 0 ? -1 : t - final;
        float fade = S((last + .52f - t) / .32f);
        float reach = S(t / .145f);
        if (span != 0 && fade > 0)
        {
            float length = span + MathF.Sign(span) * 58;
            int steps = Math.Clamp((int)(MathF.Abs(length) / 23), 16, 88);
            Vector2 Staff(float u, float lane)
            {
                float bow = Sin(u * MathF.PI);
                return Spine(u) + new Vector2(0, lane * (11 + 4 * bow));
            }
            for (int lane = -2; lane <= 2; lane++)
            {
                var prev = Staff(0, lane);
                for (int i = 1; i <= steps; i++)
                {
                    float u = reach * i / steps;
                    var p = Staff(u, lane);
                    bool purple = age >= 0 && u >= 1 - age * 3.8f;
                    float a = fade * S(u * 12) * (.78f + .2f * Sin(16 * u - t * 12 + lane));
                    L(prev, p, 6, Hue(purple, a * .16f)); L(prev, p, 1.7f, Light(purple, a)); prev = p;
                }
                if (reach < 1) Spark(prev, 9, false, fade);
            }
            for (int j = 0; j < 8; j++)
            {
                float u = (j + .65f) / 9;
                if (u > reach) continue;
                Note(Staff(u, (j * 7 % 5) - 2), .52f, age >= 0 && u >= 1 - age * 3.8f, fade * .78f, 1 + j % 2);
            }
            if (age >= 0 && age < .27f)
            {
                var p = Staff(S(1 - age * 3.8f), 0);
                Ink.DrawCircle(p, 46, Hue(true, .18f)); Spark(p, 39, true, 1);
            }
        }
        foreach (var b in beats)
        {
            float h = b.hit < 0 ? -1 : t - b.hit;
            if (h > .34f) continue;
            float f = h < 0 ? S((t - b.begin) / .15f) : 1;
            Vector2 Path(float u)
            {
                if (MathF.Abs(span) < 1 || span * (b.end.X - bard.X) < 0) return bard.Lerp(b.end, u);
                float x = (b.end.X - bard.X) / (span + MathF.Sign(span) * 58);
                float lane = (b.index % 2 == 1 ? 1 : -1) * 18 * Sin(u * MathF.PI);
                return Spine(x * u) + Vector2.Up * lane + (b.end - Spine(x)) * (u * u * u * u);
            }
            var p = Path(f);
            float a = h < 0 ? 1 : S(1 - h / .34f);
            for (int i = 0; i < 9; i++)
            {
                float u = f - .022f * i;
                if (u <= .022f) break;
                L(Path(u), Path(u - .022f), 10 - i, Hue(false, a * a * (9 - i) * .065f));
            }
            if (h >= 0)
            {
                float k = 1 - a * a * a;
                for (int j = 0; j < 11; j++)
                {
                    var d = Vector2.FromAngle(j * 2.4f + b.index);
                    var q = p + d * (k * (66 + 32 * Sin(j * 7)));
                    L(q, q + d * (a * 31), 2 + 3 * a, Hue(false, a));
                    if (j % 3 == 0) Spark(q, 10 * a, false, a);
                }
                Spark(p, 72 * a, false, a);
                p += Vector2.Up * (1 - a) * 54;
            }
            Note(p, 1.24f + .42f * (1 - a), false, a, 1 + (b.index + 1) % 2);
        }
        if (age < 0 || age > .78f) return;
        float rise = S((age - .14f) / .54f), alpha = S(age * 9) * S((.78f - age) * 4);
        var center = bard + Vector2.Up * (rise * 128 - 13);
        for (int j = 0; j < 3; j++) Ink.DrawCircle(center, 94 - 21 * j, Hue(true, .095f * alpha));
        for (int j = 0; j < 10; j++)
        {
            float z = j * 2.4f + age * 4;
            var p = center + Vector2.FromAngle(z) * (45 + 50 * rise + 19 * Sin(j));
            if (j % 3 == 0) Note(p, .68f, true, alpha, 1); else Spark(p, 8 + j, true, alpha);
        }
        Note(center, 1.64f, true, alpha, 2);
        for (int j = 0; j < 2; j++)
        {
            float z = age * 5 + j * MathF.PI;
            Ink.DrawArc(center, 67 + 21 * rise, z, z + 2.3f, 36, Hue(true, alpha), 3, true);
        }
    }
}
