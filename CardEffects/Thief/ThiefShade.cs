#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using StS2Mod.ThiefCode.Animation;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace MedievalSpire.CardEffects.ThiefShade;
internal static class Entry
{
    static readonly ConditionalWeakTable<AttackCommand, Dash> Active = new();
    static bool Fast => SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
    internal static void Play(AttackCommand cmd, List<Creature> targets)
    {
        try
        {
            if (targets.Count != 1 || Active.TryGetValue(cmd, out _)) return;
            var room = NCombatRoom.Instance;
            var owner = room?.GetCreatureNode(cmd.Attacker);
            var victim = room?.GetCreatureNode(targets[0]);
            if (!GodotObject.IsInstanceValid(owner) || !GodotObject.IsInstanceValid(victim)) return;
            Texture2D[] attack = null;
            ThiefSequenceAnimator animator = null;
            foreach (var body in owner.GetChildren().OfType<MegaCrit.Sts2.Core.Nodes.Combat.NCreatureVisuals>())
            {
                foreach (var child in body.GetChildren())
                {
                    if (child is not ThiefSequenceAnimator sequence) continue;
                    animator = body == owner.Visuals ? sequence : null;
                    attack = sequence.AttackFrames;
                    break;
                }
                if (attack != null) break;
            }
            if (attack == null || attack.Length < 14)
            {
                GD.PushWarning("[ThiefShade] missing attack frames"); return;
            }
            var start = owner.VfxSpawnPosition;
            var end = victim.VfxSpawnPosition;
            float scale = Math.Clamp((owner.GetBottomOfHitbox() - owner.GetTopOfHitbox()).Length() / 690, .25f, .72f);
            if (animator != null && owner.Visuals.GetNodeOrNull("%Visuals") is Sprite2D sprite)
            {
                float width = (sprite.ToGlobal(new Vector2(1280, 0)) - sprite.ToGlobal(Vector2.Zero)).Length();
                if (width > 100) scale = MathF.Min(width / 1280, scale * 1.04f);
                var rect = sprite.GetRect();
                start = sprite.ToGlobal(rect.Position + rect.Size * new Vector2(.5f, .48f));
            }
            var dash = new Dash(attack, start, end, scale, Fast);
            room.CombatVfxContainer.AddChild(dash.Ink);
            dash.Ink.GlobalPosition = Vector2.Zero;
            dash.Ink.TreeExiting += () => Active.Remove(cmd);
            Active.Add(cmd, dash);
            dash.Start(animator);
        }
        catch (Exception e) { GD.PushWarning("[ThiefShade] " + e.Message); }
    }
    internal static void Hit(AttackCommand cmd)
    {
        if (cmd != null && Active.TryGetValue(cmd, out var dash)) dash.Hit();
    }
}
sealed class Dash
{
    public readonly Node2D Ink = new() { Name = "ThiefShade" };
    // Same alpha mask as the preview: RGB comes from the draw command alone.
    static ShaderMaterial mask;
    static ShaderMaterial Mask()
    {
        if (mask == null)
        {
            var shader = new Shader { Code = @"shader_type canvas_item;
render_mode unshaded;
varying vec4 paint;
void vertex(){ paint = COLOR; }
void fragment(){ COLOR = vec4(paint.rgb, paint.a * texture(TEXTURE, UV).a); }" };
            mask = new ShaderMaterial { Shader = shader };
        }
        return mask;
    }
    readonly Texture2D[] frames;
    readonly Vector2 start, end;
    readonly float scale, dir, rate;
    float time, hit = -1;
    public Dash(Texture2D[] attack, Vector2 p, Vector2 q, float size, bool quick)
    {
        Ink.Material = Mask(); frames = attack; start = p; end = q; scale = size * .97f; dir = q.X >= p.X ? 1 : -1; rate = quick ? 2 : 1;
    }
    ThiefSequenceAnimator actor;
    internal double PoseFrame => hit >= 0 ? 9.02 : Math.Min(8.97, time * 60.0);
    void Unbind()
    {
        if (actor?.AttackEffect == this) actor.AttackEffect = null;
        actor = null;
    }
    void Pose()
    {
        if (actor?.AttackEffect != this) return;
        try { actor._Process(0); }
        catch (Exception e) { Unbind(); GD.PushWarning("[ThiefShade] pose " + e.Message); }
    }
    public void Start(ThiefSequenceAnimator animator)
    {
        if (animator != null)
        {
            actor = animator;
            actor.AttackEffect = this;
            Ink.TreeExiting += Unbind;
        }
        Ink.Draw += Draw;
        Ink.CreateTween().TweenMethod(Callable.From<float>(x =>
        {
            time = x;
            if (hit < 0 && x < .35f) Pose(); else Unbind();
            if (x >= 1.49f || (hit >= 0 && x - hit > (rate > 1 ? .76f : .48f))) { Ink.QueueFree(); return; }
            Ink.QueueRedraw();
        }), 0f, 1.5f, 1.5 / rate);
    }
    public void Hit() { if (hit < 0) { hit = time; Pose(); Unbind(); Ink.QueueRedraw(); } }
    static float S(float x) => Math.Clamp(x, 0, 1);
    static Color Dark(float a) => new(.035f, .026f, .085f, a);
    static Color Rim(float a) => new(.71f, .76f, 1f, a);
    static Color White(float a) => new(.9f, .96f, 1, a);
    void T(Vector2 p, Vector2 q, Vector2 r, Color col)
    {
        if (col.A > .002f && MathF.Abs((q - p).Cross(r - p)) > .04f) Ink.DrawPrimitive(new[] { p, q, r }, new[] { col, col, col }, Array.Empty<Vector2>());
    }
    void Silhouette(Vector2 p, int frame, Color tint, float angle)
    {
        Ink.DrawSetTransform(p, angle * dir, new Vector2(scale * dir, scale));
        Ink.DrawTextureRectRegion(frames[frame], new Rect2(-641, -341, 1280, 662), new Rect2(0, 0, 1280, 662), tint);
        Ink.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    void Draw()
    {
        bool quick = rate > 1;
        float age = hit < 0 ? 0 : (time - hit) * (quick ? .46f : .85f);
        float f = hit < 0 ? MathF.Min(quick ? .035f + .965f * S(time / .15f) : S((time - .033333f) / .116667f), .99f) : 1;
        if (f <= .001f) return;
        float a = S(1 - (age - .085f) / .205f) * (quick ? S(.82f + f * 3) : S(f * 6));
        var right = new Vector2(dir, 0);
        var tip = end - right * MathF.Min(scale * 477, (end - start).Length() * .34f);
        var body = start.Lerp(tip, f) + Vector2.Up * (scale * (35 + 41 * f)) + right * scale * S((age - .10f) / .20f) * 108;
        float lean = .22f + .075f * MathF.Sin(f * MathF.PI);
        int pose = age > .075f ? 13 : age > .035f ? 12 : f > .41f ? 11 : 10;
        float distance = MathF.Min((body - start).Length(), scale * 1150);
        if (a > 0)
        {
            for (int i = 0; i < 20; i++)
            {
                float z = i * 7.13f;
                float y = (i - 10) * scale * 13;
                float reach = distance * (.7f + .28f * MathF.Sin(z));
                var root = body + right * (scale * (26 + 45 * MathF.Sin(z))) + new Vector2(0, y);
                var q = root - right * reach + Vector2.Up * scale * 22 * MathF.Sin(z * 2);
                var mid = root.Lerp(q, .27f);
                T(root, mid + Vector2.Up * scale * 23, q, Dark(a * .65f));
                T(root, mid - Vector2.Up * scale * 20, q, Dark(a * .65f));
                if (i % 4 == 1) Ink.DrawLine(q, q + right * reach * .51f, Rim(.70f * a), 2.1f, true);
            }
            for (int j = 5; j >= 1; j--)
            {
                var after = body - right * distance * j * .145f;
                float fade = (6 - j) * a;
                if (j == 1 || j == 3 || j == 5)
                {
                    Silhouette(after + new Vector2(-5 * dir, -3), 10 + j % 3, Rim(.082f * fade), lean);
                }
                Silhouette(after, 10 + j % 3, Dark(.128f * fade), lean);
            }
            float edgeSize = Math.Clamp(scale * 8.5f, 3.5f, 6f);
            Silhouette(body + new Vector2(-dir * 2, -1) * edgeSize, pose, Rim(.21f * a), lean);
            Silhouette(body + new Vector2(-dir, .55f) * edgeSize, pose, Rim(.58f * a), lean);
            Silhouette(body + new Vector2(dir, -.76f) * edgeSize, pose, Rim(.98f * a), lean);
            Silhouette(body, pose, Dark(a), lean);
            var eye = body + new Vector2(dir * 200, -196).Rotated(lean * dir) * scale;
            var edge = eye + right * (17 * scale);
            T(edge, eye - Vector2.Up * 4, eye - right * distance * .55f, Rim(.65f * a));
            Ink.DrawLine(eye - right * 5, edge, White(a), 2.6f, true);
            for (int j = 0; j < 21; j++)
            {
                float u = (j * .618f + time * 2) % 1;
                var q = body - right * (distance * u + scale * 160) + Vector2.Up * (scale * (185 * MathF.Sin(j * 7.23f) + age * 505));
                var d = Vector2.FromAngle(j * 3.7f + time * 6);
                T(q + d * 6, q - d * 5, q - right * scale * (28 + u * 59), Dark(a * (1 - u)));
            }
        }
        if (hit < 0 || age >= .32f) return;
        float k = S(age / .32f), opacity = 1 - k;
        var cut = new Vector2(.82f * dir, -.57f);
        var n = cut.Orthogonal();
        var u1 = end - cut * (162 + 58 * k);
        var u2 = end + cut * (220 + 73 * k);
        for (int i = 0; i < 3; i++)
        {
            var w = n * (new[] { 19f, 6f, 2f }[i] * opacity);
            var col = i == 0 ? Dark(.93f * opacity) : i == 1 ? Rim(.86f * opacity) : White(opacity);
            T(u1, end - w, end + w, col); T(u2, end - w, end + w, col);
        }
        for (int j = 0; j < 16; j++)
        {
            var d = Vector2.FromAngle(j * 2.4f);
            var q = end + d * ((1 - opacity * opacity) * (90 + 43 * MathF.Sin(j * 7)));
            T(q + d * 35 * opacity, q - d.Orthogonal() * 4 * opacity, q + d.Orthogonal() * 4 * opacity, j % 4 == 0 ? White(opacity) : Dark(opacity));
        }
    }
}
