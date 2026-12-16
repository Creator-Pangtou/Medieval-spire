#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using StS2Mod.PaladinCode.Animation;
using System.Runtime.CompilerServices;
using Godot;
using StS2Mod.StS2ModCode.Animation;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace MedievalSpire.CardEffects.PaladinRadiance;
internal static class Entry
{
    static readonly ConditionalWeakTable<AttackCommand, Strike> Active = new();
    static bool Fast => SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
    internal static void Initialize()
    {
        try
        {
            Strike.Prepare();

            GD.Print("[PaladinRadiance] 0.2.3 ready");
        }
        catch (Exception e) { GD.PushWarning("[PaladinRadiance] " + e); }
    }
    internal static void GreatHammer(AttackCommand cmd, List<Creature> targets)
        => Launch(cmd, targets, true);
    internal static void HolySmite(AttackCommand cmd, List<Creature> targets)
        => Launch(cmd, targets, false, true);
    internal static void FistOfHeaven(AttackCommand cmd, List<Creature> targets)
        => Launch(cmd, targets, false);
    static void Launch(AttackCommand cmd, List<Creature> targets, bool hammer, bool smite = false)
    {
        try
        {
            var room = NCombatRoom.Instance;
            if (room == null || targets.Count == 0) return;
            if (!Active.TryGetValue(cmd, out var scene))
            {
                scene = new Strike(hammer, Fast);
                if (smite)
                {
                    var info = cmd.CardPlay?.Resources;
                    int spent = info?.EnergySpent ?? 0;
                    scene.Cost = Math.Max(0, spent > 0 ? spent : info?.EnergyValue ?? 0);
                    var actor = room.GetCreatureNode(cmd.Attacker);
                    if (!GodotObject.IsInstanceValid(actor)) return;
                    scene.Source = actor.VfxSpawnPosition;
                    scene.Ground = actor.GetBottomOfHitbox().Y;
                }
                room.CombatVfxContainer.AddChild(scene.Ink);
                scene.Ink.GlobalPosition = Vector2.Zero;
                scene.Ink.TreeExiting += () => Active.Remove(cmd);
                Active.Add(cmd, scene);
                scene.Start();
                if (hammer || smite) scene.Bind(cmd.Attacker);
            }
            if (scene.Launch(targets) && cmd.HitVfx == (smite ? "vfx/vfx_attack_slash" : "vfx/vfx_attack_blunt")) cmd.WithHitFx(null, cmd.HitSfx, cmd.TmpHitSfx);
        }
        catch (Exception e) { GD.PushWarning("[PaladinRadiance] " + e.Message); }
    }
    internal static void Hit(AttackCommand cmd)
    {
        if (cmd != null && Active.TryGetValue(cmd, out var scene)) scene.Impact();
    }
}
sealed class Strike
{
    public readonly Node2D Ink = new() { Name = "PaladinRadiance" };
    readonly bool hammer, fast;
    readonly List<Blow> blows = new();
    sealed class Blow { public Vector2 goal; public float start, hit = -1; public int wave; }
    float time, last;
    int wave;
    const float SwingStart = .50f;
    const float SwingLength = 1f - SwingStart;
    float SwingTime => fast ? AttackTiming.FastImpact : AttackTiming.Impact;
    public Strike(bool heavy, bool quick) { hammer = heavy; fast = quick; }
    // Only the actor currently playing GreatHammer or HolySmite follows this clock.
    PaladinSequenceAnimator actor;
    double pose;
    internal double PoseFrame => pose;
    public void Bind(Creature caster)
    {
        if (caster == null) return;
        var node = NCombatRoom.Instance?.GetCreatureNode(caster);
        if (!GodotObject.IsInstanceValid(node) || node.Visuals == null) return;
        foreach (var child in node.Visuals.GetChildren())
        {
            if (child is not PaladinSequenceAnimator animator) continue;
            actor = animator;
            actor.AttackEffect = this;
            Ink.TreeExiting += Detach;
            return;
        }
    }
    void Detach()
    {
        if (actor?.AttackEffect == this) actor.AttackEffect = null;
        actor = null;
    }
    void MatchPose(bool contact)
    {
        if (actor?.AttackEffect != this) return;
        try
        {
            float f = S(time / SwingTime);
            pose = contact ? 11.03 : Math.Min(10.95, f < SwingStart ? 8 * f / SwingStart : 8 + 3 * (f - SwingStart) / SwingLength);
            if (Cost >= 0)
            {
                float launch = SwingTime * .6f;
                contact = contact || time >= launch;
                pose = contact ? 11.03 : Math.Min(10.98, 11 * time / launch);
            }
            actor._Process(0);
            if (contact) Detach();
        }
        catch (Exception e) { Detach(); GD.PushWarning("[PaladinRadiance] pose " + e.Message); }
    }
    public void Start()
    {
        Ink.Draw += Draw;
        float prev = 0;
        Ink.CreateTween().SetLoops().TweenMethod(Callable.From<float>(x =>
        {
            time += x < prev ? 10 + x - prev : x - prev; prev = x;
            if (time - last > (fast ? .68f : 1.12f)) { Ink.QueueFree(); return; }
            MatchPose(false);
            Ink.QueueRedraw();
        }), 0f, 10f, 10);
    }
    public bool Launch(List<Creature> targets)
    {
        int n = blows.Count; wave++; last = time;
        foreach (var target in targets)
        {
            var node = NCombatRoom.Instance?.GetCreatureNode(target);
            if (GodotObject.IsInstanceValid(node)) blows.Add(new Blow { goal = node.VfxSpawnPosition, start = time, wave = wave });
        }
        return blows.Count > n;
    }
    public void Impact() { MatchPose(true); last = time; foreach (var b in blows) if (b.hit < 0) b.hit = time; }
    static float S(float v) => Math.Clamp(v, 0, 1);
    static float Sin(float v) => MathF.Sin(v);
    static float Cos(float v) => MathF.Cos(v);
    static Color C(int rgb, float a) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    const int white = 0xfff9cb, gold = 0xffcc43, amber = 0xf89920, ochre = 0x9a501c, shadow = 0x432a2c;
    void L(Vector2 p, Vector2 q, float w, int color, float a) { if (a > .002f) Ink.DrawLine(p, q, C(color, a), w, true); }
    void T(Vector2 p, Vector2 q, Vector2 r, int color, float a)
    {
        if (a > .002f && MathF.Abs((q - p).Cross(r - p)) > .02f) Ink.DrawPolygon(new[] { p, q, r }, new[] { C(color, a) });
    }
    void Draw()
    {
        foreach (var b in blows)
        {
            float h = b.hit < 0 ? -1 : (time - b.hit) * (fast ? 1.65f : 1);
            if (h > .62f) continue;
            if (Cost >= 0) { GroundSlash(b.goal, time - b.start, h); continue; }
            float f = h >= 0 ? 1 : S((time - b.start) / (hammer ? SwingTime : (fast ? .1f : .15f)));
            Vector2 d = Vector2.FromAngle(hammer ? .91f : b.wave % 2 == 1 ? .99f : 1.07f);
            if (hammer) Hammer(b.goal, d, f, h); else Fist(b.goal, d, f, h, b.wave);
            if (h >= 0) Burst(b.goal, h);
        }
    }
    static Texture2D fistTex, hammerTex, finTex;
    internal static Texture2D Radiance => fistTex;
    internal static Texture2D HammerArt => hammerTex;
    static Texture2D Load(string name)
    {
        using var file = typeof(Strike).Assembly.GetManifestResourceStream("MedievalSpire.CardEffects." + name + ".png");
        using var data = new System.IO.MemoryStream();
        file.CopyTo(data);
        using var img = new Image();
        if (img.LoadPngFromBuffer(data.ToArray()) != Error.Ok) throw new InvalidOperationException(name);
        return ImageTexture.CreateFromImage(img);
    }
    public static void Prepare() { fistTex = Load("radiance"); hammerTex = Load("hammer"); finTex = Load("fin"); }
    void Paint(Vector2 pos, float z, float size, float a, bool heavy)
    {
        if (a <= .001f) return;
        var dim = heavy ? new Vector2(620, 960) : new Vector2(880, 480);
        var origin = heavy ? new Vector2(295, 914) : new Vector2(626, 240);
        Ink.DrawSetTransform(pos, z, Vector2.One * size * .5f);
        Ink.DrawTextureRectRegion(heavy ? hammerTex : fistTex, new Rect2(-origin, dim), new Rect2(Vector2.Zero, dim), new Color(1, 1, 1, a));
        Ink.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    void Fist(Vector2 goal, Vector2 axis, float f, float h, int index)
    {
        float alpha = h < 0 ? 1 : S(1 - h / .155f);
        float size = (index == 1 ? .93f : 1.05f) * (.8f + .2f * f);
        var p = goal - axis * (410 * (1 - f) + 59 * size);
        Paint(p, axis.Angle(), size, alpha, false);
    }
    public int Cost = -1;
    public Vector2 Source;
    public float Ground;
    void GroundSlash(Vector2 goal, float elapsed, float h)
    {
        float wind = SwingTime * .6f, duration = SwingTime - wind;
        float dir = goal.X >= Source.X ? 1 : -1;
        float height = Ink.GetViewportRect().Size.Y;
        if (height < 1) return;
        float portion = Cost <= 6 ? .49f + .075f * Cost : .94f + .045f * (1 - 6f / Cost);
        float ground = Ground > 0 && Ground <= height ? Ground : Math.Clamp(Source.Y + .17f * height, .3f * height, height);
        float radius = ground * portion * .5f;
        var origin = Source + new Vector2(dir * MathF.Min(142, MathF.Abs(goal.X - Source.X) * .35f), ground - Source.Y);
        if (elapsed < wind && h < 0)
        {
            float s = S((elapsed - wind + .13f) / .13f);
            if (s > 0)
            {
                Ink.DrawCircle(origin, 32 * s, C(gold, .15f * s));
                for (int j = 0; j < 9; j++)
                {
                    var d = Vector2.FromAngle(j * 2.4f + .7f * s);
                    var q = origin + d * (74 * (1 - s) + 3);
                    L(q, q + d * 15, 2, white, s);
                }
            }
            return;
        }
        float f = h < 0 ? S((elapsed - wind) / duration) : 1;
        float fade = h < 0 ? 1 : S(1 - h / .27f);
        float growth = .34f + .66f * S(f * 2.45f);

        float pass = h < 0 ? 0 : 1 - fade * fade;
        float span = radius * 2 * growth;
        float scale = span / 1024;
        float vHit = S((ground - goal.Y) / (2 * radius));
        float offset = (18 * vHit + 200 * vHit * vHit + 160 * MathF.Pow(vHit, 4) + 175 * MathF.Pow(vHit, 8)) * radius / 512;
        float x = origin.X + (goal.X + dir * offset - origin.X) * f;
        var edge = new Vector2(x + dir * pass * radius * .58f, ground);
        if (fade > 0)
        {
            void Blade(float shift, float a)
            {
                Ink.DrawSetTransform(edge - new Vector2(dir * shift, 0), 0, new Vector2(dir * scale, scale));
                Ink.DrawTextureRectRegion(finTex, new Rect2(-678, -1100, 752, 1152), new Rect2(0, 0, 752, 1152), new Color(1, 1, 1, a));
                Ink.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            }
            for (int i = 3; i >= 1; i--) Blade(i * span * .038f, fade * .035f * (4 - i));
            Blade(0, fade);
            var along = new Vector2(dir, 0);
            for (int j = 0; j < 4; j++)
            {
                float len = span * (.48f + j * .061f);
                var head = edge + along * (12 + 2 * j);
                T(head, edge - along * span * .23f + Vector2.Up * (5 + j * 4), edge - along * len, j == 0 ? white : gold, fade * (.82f - .19f * j));
            }
            L(edge - along * span * .36f, edge + along * 13, 3, white, fade);
            for (int j = 0; j < 17 + Math.Min(6, Cost) * 4; j++)
            {
                float u = (j * .618f + f * .88f + pass * .55f) % 1;
                float lift = (j % 4 == 0 ? .68f : .16f) * (.52f + .46f * Sin(j * 7.41f));
                float y = lift * span * Sin(MathF.PI * u);
                float back = (j % 4 == 0 ? .29f : 0) + u * .44f;
                var q = edge - along * (span * back) + Vector2.Up * (y + 4);
                float sz = (2 + 3 * MathF.Abs(Sin(j * 41))) * (.65f + portion * .56f);
                var tangent = new Vector2(dir, .54f - u) * sz;
                var side = tangent.Orthogonal() * .53f;
                T(q + tangent, q - tangent, q + side, gold, fade * (1 - u));
                T(q + tangent, q - tangent, q - side, white, fade * (1 - u));
            }
        }
        if (h < 0 || h > .36f) return;
        float a = 1 - h / .36f;
        for (int j = 0; j < 17; j++)
        {
            var d = Vector2.FromAngle(j * 2.4f);
            var q = goal + d * (1 - a * a) * (46 + radius * .37f) * (1 + .45f * Sin(j * 4));
            L(q, q + d * (23 * a), 1 + j % 3, j % 3 == 0 ? white : gold, a);
        }
        Ink.DrawCircle(goal, 68 * a, C(gold, .22f * a));
        var slash = new Vector2(dir * .15f, -1) * MathF.Min(radius * .8f, 161) * a;
        var cut = new Vector2(12 * a, 0);
        T(goal - slash, goal + cut, goal - cut, white, a);
        T(goal + slash, goal + cut, goal - cut, white, a);
    }
    void Hammer(Vector2 goal, Vector2 d, float f, float h)
    {
        float a = h < 0 ? S(f * 6) : S((.39f - h) / .18f);
        if (a <= 0) return;
        // Texture coordinates: pommel (295,914), impact face (578,222).
        // Keep the entire swing, including all afterimages, fixed to the pommel.
        float contact = d.Angle();
        var pivot = goal - new Vector2(141.5f, -346f).Rotated(contact);
        float Swing(float progress)
        {
            float wind = S(progress / .42f);
            float fall = S((progress - SwingStart) / SwingLength);
            return contact - 1.08f - .29f * wind * wind * (3 - 2 * wind) + 1.37f * fall * fall;
        }
        if (h < 0) f = MathF.Min(f, .992f);
        float angle = Swing(f);
        if (h >= 0)
        {
            float recovery = S((h - .072f) / .30f);
            angle = contact - .13f * Sin(recovery * MathF.PI) * MathF.Exp(-1.7f * recovery);
        }
        else if (f > SwingStart)
        {
            float speed = S((f - SwingStart) / SwingLength);
            for (int j = 6; j >= 1; j--)
            {
                float weight = 1 - j / 7f;
                Paint(pivot, Swing(f - .014f * j), 1, .31f * weight * weight * speed, true);
            }
            // The two warm streaks track the outer rim and the rear bevel.
            for (int band = 0; band < 2; band++)
            {
                var edge = band == 0 ? new Vector2(-85, -411) : new Vector2(-108, -351);
                Vector2 Trail(float u) => pivot + edge.Rotated(Swing(f - u * (band == 0 ? .115f : .08f)));
                for (int i = 0; i < 22; i++)
                {
                    float u = i / 22f, fade = (1 - u) * speed;
                    var p = Trail(u); var q = Trail((i + 1) / 22f);
                    if ((p - q).Length() < .1f) continue;
                    L(p, q, 1 + 13 * fade, 0xf2b65d, .15f * fade);
                    L(p, q, .8f + 3 * fade, band == 0 ? 0xffe4a7 : 0xeab971, .78f * fade);
                }
            }
        }
        Paint(pivot, angle, 1, a, true);
    }
    internal void Burst(Vector2 goal, float h)
    {
        float k = S(h / (hammer ? .52f : .32f)), a = 1 - k;
        if (a <= 0) return;
        float spread = 1 - a * a * a;
        float r = hammer ? 157 : 100;
        for (int i = 0; i < 10; i++) Ink.DrawCircle(goal, r * (.35f + .068f * i) * a, C(i < 4 ? white : gold, a * .105f));
        for (int j = 0; j < 22; j++)
        {
            var d = Vector2.FromAngle(j * 2.4f);
            var q = goal + d * (spread * r * (.5f + .8f * MathF.Abs(Sin(j * 9)))) + new Vector2(0, k * k * 95);
            L(q, q + d * (a * (9 + 19 * MathF.Abs(Sin(j)))), 1 + j % 3, j % 3 == 0 ? white : gold, a * a);
            if (hammer)
            {
                var chip = goal + d * (spread * r * .87f) + new Vector2(0, 179 * k * k - 90 * k);
                var v = d.Orthogonal();
                T(chip, chip + d * 15 * a, chip + v * 8 * a, 0x564440, a);
                T(chip, chip + d * 15 * a, chip - v * 6 * a, 0xb6a395, a);
            }
        }
        for (int j = 0; j < 2; j++) Ink.DrawArc(goal, r * (.14f + spread * .8f) + j * 5, 0, Mathf.Tau, 80, C(j == 0 ? gold : white, a * a * .63f), 2 + a * 3, true);
    }
}
