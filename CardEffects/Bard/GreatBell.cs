#nullable disable
using System;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
namespace MedievalSpire.CardEffects.BardCoda;
sealed class GreatBell
{
    static AudioStreamWav sample;
    internal static AudioStreamWav Chime()
    {
        if (sample != null) return sample;
        using var s = typeof(GreatBell).Assembly.GetManifestResourceStream("MedievalSpire.CardEffects.chime.wav");
        using var reader = new BinaryReader(s);
        s.Position = 44;
        return sample = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = 24000,
            Stereo = false,
            Data = reader.ReadBytes((int)s.Length - 44)
        };
    }
    readonly Node2D ink = new() { Name = "BardGreatBell" };
    float t, angle, k, alpha;
    Vector2 pivot;
    int strikes;
    public void Play(bool fast)
    {
        var room = NCombatRoom.Instance;
        if (room == null) return;
        room.CombatVfxContainer.AddChild(ink);
        ink.GlobalPosition = Vector2.Zero;
        ink.Draw += Draw;
        float rate = fast ? 1.6f : 1;
        ink.CreateTween().TweenMethod(Callable.From<float>(x =>
        {
            t = x;
            while (strikes < 2 && t >= (strikes == 0 ? .48f : 1.44f))
            {
                strikes++;
                try
                {
                    var player = new AudioStreamPlayer { Stream = Chime(), Bus = "SFX", VolumeDb = strikes == 1 ? 0 : -.82f };
                    room.CombatVfxContainer.AddChild(player);
                    player.Finished += player.QueueFree;
                    player.Play();
                }
                catch (Exception e) { GD.PushWarning("[BardCoda] chime " + e.Message); }
            }
            if (x >= 2.45f) ink.QueueFree(); else ink.QueueRedraw();
        }), 0f, 2.46f, 2.46 / rate);
    }
    static float S(float x) => Math.Clamp(x, 0, 1);
    static float Ease(float x) => x * x * (3 - 2 * x);
    static float Sin(float x) => MathF.Sin(x);
    static float Cos(float x) => MathF.Cos(x);
    static Color C(int rgb, float a = 1) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    void Tri(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        if (MathF.Abs((b - a).Cross(c - a)) > .03f && color.A > .002f) ink.DrawPolygon(new[] { a, b, c }, new[] { color });
    }
    void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        Tri(a, b, c, color); Tri(a, c, d, color);
    }
    void Line(Vector2 a, Vector2 b, int rgb, float w, float opacity = 1) => ink.DrawLine(a, b, C(rgb, opacity), w * k, true);
    Vector2 P(float x, float y) => pivot + new Vector2(x * Cos(angle) - y * Sin(angle), x * Sin(angle) + y * Cos(angle)) * k;
    static readonly (float y, float r, float shade)[] bands ={
        (43,28,.72f),(57,69,1.08f),(74,102,.92f),(105,126,1.07f),
        (118,128,.56f),(122,130,1.3f),(132,130,.8f),(268,150,.8f),
        (275,155,1.12f),(284,157,.54f),(326,195,.91f),(337,213,1.27f),
        (350,216,.93f),(360,209,.53f)};
    static readonly int[] bronze = { 0x784224, 0xd89948, 0xffdf80, 0xe8b65e, 0xad713c, 0x88502f, 0x63331e, 0x4e271d, 0x391e18, 0x23161a, 0x100f18, 0x41251e };
    void Draw()
    {
        var size = ink.GetViewportRect().Size;
        k = MathF.Min(size.X / 1500f, size.Y / 770f);
        float enter = Ease(S(t / .245f)), leave = Ease(S((t - 1.94f) / .46f));
        pivot = new Vector2(size.X * .5f, 62 * k);
        alpha = enter * (1 - leave);
        ink.Modulate = new Color(1, 1, 1, alpha);
        angle = .328f * Sin(t * MathF.PI / .96f) * Ease(S(t / .32f)) * (1 - Ease(S((t - 1.44f) / .61f)));
        float flare = MathF.Max(S(1 - MathF.Abs(t - .48f) * 5), S(1 - MathF.Abs(t - 1.44f) * 5));
        var mouth = P(0, 350);
        var floor = size * .5f + new Vector2(0, 298 * k);
        Quad(Vector2.Zero, new Vector2(size.X, 0), size, new Vector2(0, size.Y), C(0x05051a, .32f));
        for (int j = 0; j < 12; j++)
        {
            float z = j * Mathf.Tau / 12 + .09f;
            var d = Vector2.FromAngle(z); var v = new Vector2(-d.Y, d.X);
            Tri(mouth + d * 93 * k, mouth + (d * 520 + v * 36) * k, mouth + d * 595 * k, C(0x157ab2, .045f + .2f * flare));
        }
        for (int j = 5; j >= 1; j--) ink.DrawCircle(P(0, 230), (197 + 31 * j) * k, C(0x1495c1, .028f + .035f * flare));
        for (int j = 0; j < 2; j++) Wave(floor, t - (j == 0 ? .48f : 1.44f), j);
        Line(new Vector2(pivot.X, -2), pivot, 0x0d0a10, 22);
        Line(new Vector2(pivot.X, -2), pivot, 0x946133, 13);
        for (int j = 0; j < 4; j++) Line(pivot + new Vector2(-6, -16 * j - 9) * k, pivot + new Vector2(6, -16 * j) * k, 0x4c2a18, 4);
        ink.DrawArc(pivot, 35 * k, 0, Mathf.Tau, 30, C(0x31c4ec), 24 * k, true);
        ink.DrawArc(pivot, 35 * k, 0, Mathf.Tau, 30, C(0x613719), 17 * k, true);
        ink.DrawArc(pivot, 35 * k, 2.4f, 4.9f, 14, C(0xe6ae58), 9 * k, true);
        Line(P(0, 29), P(0, 62), 0x30201b, 41); Line(P(-9, 29), P(-9, 62), 0xc3863d, 12);
        Vector2 Rim(int b, float z) => P(bands[b].r * Sin(z), bands[b].y - bands[b].r * .173f * Cos(z));
        for (int j = 0; j < 24; j++)
        {
            float z = j * Mathf.Tau / 24;
            Tri(P(0, 360), Rim(13, z), Rim(13, z + Mathf.Tau / 24), C(0x100b12));
            Line(Rim(13, z), Rim(13, z + Mathf.Tau / 24), 0x31bfe8, 5);
        }
        for (int b = 0; b < bands.Length - 1; b++)
        {
            for (int j = 0; j < 12; j++)
            {
                float z = (j - 6) * MathF.PI / 12, e = z + MathF.PI / 12;
                var color = C(bronze[j]); float m = bands[b].shade;
                color = new Color(S(color.R * m), S(color.G * m), S(color.B * m));
                Quad(Rim(b, z), Rim(b, e), Rim(b + 1, e), Rim(b + 1, z), color);
                if (j == 0 || j == 11) Line(Rim(b, j == 0 ? z : e), Rim(b + 1, j == 0 ? z : e), 0x35c8ef, 5);
                if (j % 2 == 0 && b == 6) Tri(Rim(b, z), Rim(b, z + .036f), Rim(b + 1, z), C(0x180f12, .78f));
                if (b == 10 || b == 4) Line(Rim(b, z), Rim(b, e), 0xffdd78, 2.6f, .7f);
            }
        }
        for (int j = -2; j <= 2; j++)
        {
            float x = 58 * j, y = 169 + 4 * j * j, w = 16 - 2 * j * j;
            Quad(P(x, y - 30), P(x + w, y), P(x, y + 30), P(x - w, y), C(0x2d1716));
            Tri(P(x, y - 29), P(x + w, y), P(x, y + 23), C(j < 0 ? 0xb77c3a : 0x734128));
            Line(P(x - w, y), P(x, y + 30), 0xf0bb56, 2);
        }
        Lintel();
        Wave(mouth, t - .48f, 2);
        Wave(mouth, t - 1.44f, 3);
    }
    void Lintel()
    {
        float swing = angle * 1.29f + .04f * Sin(t * 9);
        float x = 336 * Sin(swing);
        var q = P(x, 354);
        Vector2 D(float dx, float dy) => q + new Vector2(dx, dy).Rotated(angle - swing) * k;
        Line(D(0, -12), D(0, 55), 0x673721, 21);
        Line(D(-5, -10), D(-5, 53), 0xe9b657, 5);
        Quad(D(0, 15), D(36, 43), D(0, 112), D(-36, 43), C(0x32c1e8));
        Tri(D(-32, 43), D(0, 18), D(32, 43), C(0x996031));
        Tri(D(-32, 43), D(0, 102), D(0, 43), C(0xffdc74));
        Tri(D(32, 43), D(0, 102), D(0, 43), C(0x48251b));
    }
    void Wave(Vector2 center, float age, int j)
    {
        if (age < 0 || age > .89f) return;
        float u = age / .89f, a = 1 - u * u, r = (j >= 2 ? 154 : 66) + (j >= 2 ? 416 : 620) * (1 - (1 - u) * (1 - u));
        if (j >= 2) center += Vector2.Up * (u * 134 * k);
        Vector2 E(float z, float rad) => center + new Vector2(Cos(z) * rad, Sin(z) * rad * (j >= 2 ? .16f : .125f)) * k;
        for (int m = 0; m < 3; m++)
        {
            float start = m * Mathf.Tau / 3 + j + u * (j % 2 == 0 ? 2 : -2);
            for (int i = 0; i < 15; i++)
            {
                float z = start + i * .121f, e = z + .122f;
                float w = 25 * a * Sin(i * MathF.PI / 15), v = 25 * a * Sin((i + 1) * MathF.PI / 15);
                Quad(E(z, r), E(e, r), E(e, r - v), E(z, r - w), C(0xff9622, a));
                Quad(E(z, r), E(e, r), E(e, r - v * .54f), E(z, r - w * .54f), C(0xffec86, a));
            }
            Tri(E(start + .3f, r - 7), E(start + .56f, r), E(start + .48f, r + 62 * a), C(0xffbd38, a));
        }
    }
}
