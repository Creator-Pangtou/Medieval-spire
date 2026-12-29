using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using StS2Mod.StS2ModCode;

namespace StS2Mod.BardCode.Vfx;

internal static class CurtainCallVfx
{
    private static readonly Dictionary<string, Texture2D> Art = new();
    private static AudioStreamWav? chord;
    private const float Impact = .93f;

    private static byte[] Read(string name)
    {
        using var file = typeof(CurtainCallVfx).Assembly.GetManifestResourceStream("BardFinale." + name)
            ?? throw new InvalidOperationException(name);
        byte[] bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    public static async Task Play(IReadOnlyList<Creature> targets, bool encore)
    {
        float normal = encore ? .36f : Impact;
        float fast = encore ? .21f : .52f;
        Node2D? layer = null;
        try
        {
            if (global::MedievalSpire.CardEffects.Bootstrap.Enabled && NCombatRoom.Instance?.CombatVfxContainer is { } parent)
            {
                var mode = SaveManager.Instance.PrefsSave.FastMode;
                float lead = mode == FastModeType.Instant ? 0 : mode == FastModeType.Fast ? fast : normal;
                var anchors = new List<(Vector2 center, Vector2 foot)>();
                foreach (var target in targets)
                    if (target.IsAlive && target.GetCreatureNode() is { } node)
                        anchors.Add((node.VfxSpawnPosition, node.GetBottomOfHitbox()));

                if (anchors.Count > 0 && parent.IsInsideTree() && !(encore && lead == 0))
                {
                    layer = new Node2D { Name = "BardFinale", ZIndex = 6 };
                    parent.AddChildSafely(layer);
                    Start(layer, anchors, lead, encore);
                }
            }
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(layer)) layer!.QueueFree();
            MainFile.Logger.Warn($"[CurtainCall] {e.Message}");
        }
        await Cmd.CustomScaledWait(fast, normal);
    }

    private static void Start(Node2D layer, List<(Vector2 center, Vector2 foot)> anchors, float lead, bool encore)
    {
        if (!layer.IsInsideTree()) { layer.QueueFree(); return; }
        foreach (string key in new[] { "dim", "beam", "pool", "velvet", "halo", "void", "cut", "ash", "dust" })
        {
            if (Art.ContainsKey(key)) continue;
            using var image = new Image();
            if (image.LoadPngFromBuffer(Read(key + ".png")) != Error.Ok) throw new InvalidOperationException(key);
            Art[key] = ImageTexture.CreateFromImage(image);
        }

        float t = lead == 0 ? Impact : encore ? .57f : 0;
        var points = new List<(float x, float y, float foot)>(anchors.Count);
        layer.Draw += () =>
        {
            var size = layer.GetViewportRect().Size;
            if (size.Y <= 0) return;
            float scale = size.Y / 720;
            var canvas = layer.GetCanvasTransform();
            var inverse = layer.GetGlobalTransformWithCanvas().AffineInverse();
            points.Clear();
            foreach (var a in anchors)
            {
                var p = canvas * a.center / scale;
                points.Add((p.X, p.Y, (canvas * a.foot).Y / scale));
            }
            // 屏幕空间绘制幕布，敌人落点每帧跟随战斗相机。
            DrawFrame(t, size.X / scale, points, (key,x,y,w,h,r,alpha) =>
            {
                if (alpha <= 0 || w == 0 || h <= 0) return;
                var transform = new Transform2D(r, new Vector2(x,y) * scale);
                if (w < 0) transform.X = -transform.X;
                layer.DrawSetTransformMatrix(inverse * transform);
                var rect = new Rect2(-Math.Abs(w)*scale/2, -h*scale/2, Math.Abs(w)*scale, h*scale);
                layer.DrawTextureRect(Art[key], rect, false, new Color(1,1,1,Math.Min(1,alpha)));
            });
        };
        var tween = layer.CreateTween();
        var update = Callable.From<float>(v => { t = v; layer.QueueRedraw(); });
        if (lead > 0) tween.TweenMethod(update, t, Impact, lead);
        tween.TweenMethod(update, Impact, 1.86f, .93f);
        tween.TweenCallback(Callable.From(layer.QueueFree));

        chord ??= AudioStreamWav.LoadFromBuffer(Read("chord.wav"));
        var audio = new AudioStreamPlayer { Stream = chord, Bus = "SFX", VolumeDb = encore ? -7 : -3 };
        layer.AddChild(audio);
        audio.Play(Impact - lead);
    }

    private static void DrawFrame(float t, float width, List<(float x,float y,float foot)> points,
        Action<string,float,float,float,float,float,float> draw)
    {
        static float Ease(float u)
        {
            u = Math.Clamp(u, 0, 1);
            return u*u*(3-2*u);
        }
        float d = t-Impact;
        float stage = Ease(t/.33f)*(1-Ease((d-.12f)/.53f));
        float light = Ease((t-.24f)/.16f)*(1-Ease((d+.045f)/.12f));
        float focus = Ease((t-.49f)/.43f);
        float s = points.Count >= 3 ? .72f : points.Count == 2 ? .88f : 1;
        draw("dim",width/2,360,width,720,0,.55f*stage);
        foreach (var (x,y,foot) in points)
        {
            float w = (410-145*focus)*s;
            float floor = Math.Clamp(foot, y+8, Math.Max(y+8,720));
            draw("pool",x,floor,w,82,0,light);
            draw("beam",x,floor*.5f,w,floor*1.05f,0,light);
            draw("halo",x,y,w,w,0,light*(.17f+.25f*focus));
            for (int i=0; i<24; i++)
            {
                float h = (i*.618f+t*.21f)%1;
                float a = 2+2*MathF.Sin(i*79+t*7);
                draw("dust",x+MathF.Sin(i*15+t)*h*w*.34f,h*floor,a,a*1.65f,i+t,light*.8f);
            }
        }
        float curtain = 224*(1-Ease(t/.32f)+Ease((d-.13f)/.49f)) + 7 - 6*MathF.Sin(12*t);
        draw("velvet",112-curtain,360,224,720,0,stage);
        draw("velvet",width-112+curtain,360,-224,720,0,stage);
        if (d < -.09f || d > .68f) return;
        foreach (var (x,y,_) in points)
        {
            float a = Ease((d+.09f)/.09f);
            float u = Math.Max(d,0);
            float fade = 1-Ease((u-.08f)/.31f);
            float radius = s*(140+295*a+120*Ease(u/.2f));
            draw("void",x,y,radius,radius,-.7f+u*3,a*fade);
            draw("halo",x,y,510*s,510*s,0,a*.35f*(1-Ease(u/.21f)));
            float slash = s*(100+480*a+230*Ease(u/.29f));
            draw("cut",x,y,slash,164*fade,-.24f,a*fade);
            draw("cut",x,y,slash*.63f,71*fade,1.34f,a*fade);
            if (d < 0) continue;
            for (int i=0;i<52;i++)
            {
                float angle = i*2.4f;
                float travel = s*(34+(103+i*79%192)*(1-MathF.Exp(-u*7)));
                float k = (1-Ease((u-.09f)/(.23f+.034f*(i%10))))*s;
                float b = (i%3 == 0 ? 19 : 7)*k;
                draw(i%3 == 0 ? "ash" : "dust",x+MathF.Cos(angle)*travel,
                    y+.81f*MathF.Sin(angle)*travel+u*u*203,b,b*(2+i%4),angle+1.57f+u*(i%6),k);
            }
        }
    }
}
