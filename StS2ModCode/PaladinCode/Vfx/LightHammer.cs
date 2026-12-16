using Godot;
using System;

namespace StS2Mod.PaladinCode.Vfx;

/// <summary>用圣骑士原锤的轮廓生成发光体，拖尾取自天堂之拳的光束部分。</summary>
internal sealed class LightHammer
{
    private const string ShaderCode = """
        shader_type canvas_item;
        render_mode unshaded;
        varying float opacity;
        void vertex() { opacity = COLOR.a; }
        void fragment() {
            vec4 src = texture(TEXTURE, UV);
            float edge = textureLod(TEXTURE, UV, 3.5).a;
            float near_glow = textureLod(TEXTURE, UV, 5.0).a;
            float far_glow = textureLod(TEXTURE, UV, 6.2).a;
            float hot = smoothstep(0.08, 0.93, edge);
            vec3 gold = vec3(1.0, 0.61, 0.06);
            vec3 lit = mix(gold, vec3(1.0, 0.91, 0.28), near_glow);
            // 用原图明暗保留锤面的切面，避免大片纯白盖住目标。
            float value = dot(src.rgb, vec3(0.299, 0.587, 0.114));
            vec3 core = mix(vec3(0.86, 0.54, 0.18), vec3(1.0, 0.93, 0.73),
                            smoothstep(0.12, 0.96, value));
            lit = mix(lit, core, hot);
            // 留下锤面日纹和金箍的暗金色细节。
            float trim = smoothstep(0.12, 0.36, src.r-src.b);
            lit = mix(lit, vec3(0.95, 0.60, 0.12), trim * src.a * 0.64);
            float a = max(src.a, min(1.0, edge * 0.63 + near_glow * 0.47 + far_glow * 0.27));
            vec2 fade = smoothstep(vec2(0.0), vec2(0.11), min(UV, 1.0-UV));
            COLOR = vec4(lit, a * fade.x * fade.y * opacity);
        }
        """;

    private static ImageTexture? padded;
    private static ShaderMaterial? material;
    private const float Scale = .435f;
    private readonly Sprite2D hammer;
    private readonly Node2D trail;
    private readonly Texture2D beam;
    private readonly float delay;
    private float progress, opacity;

    internal LightHammer(Node2D parent, Texture2D art, Texture2D radiance, float delay)
    {
        if (padded == null)
        {
            using var src = art.GetImage();
            using var canvas = Image.CreateEmpty(1024, 1344, false, src.GetFormat());
            canvas.BlitRect(src, new Rect2I(Vector2I.Zero, src.GetSize()), new Vector2I(202, 192));
            canvas.GenerateMipmaps();
            padded = ImageTexture.CreateFromImage(canvas);
            material = new ShaderMaterial { Shader = new Shader { Code = ShaderCode } };
        }
        this.delay = delay;
        beam = radiance;
        trail = new Node2D { ShowBehindParent = true };
        parent.AddChild(trail);
        trail.Draw += DrawTrail;
        hammer = new Sprite2D
        {
            ShowBehindParent = true, Texture = padded, Material = material,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            Centered = false, Offset = new Vector2(-512, -398),
            Scale = Vector2.One * Scale, Rotation = Mathf.Pi
        };
        parent.AddChild(hammer);
    }

    private void DrawTrail()
    {
        if (opacity <= 0) return;
        float length = 235 + 205 * progress;
        trail.DrawSetTransform(Vector2.Zero, Mathf.Pi * .5f, Vector2.One);
        trail.DrawTextureRectRegion(beam, new Rect2(-length, -139, length, 278),
            new Rect2(0, 0, 450, 480), new Color(1, 1, 1, opacity));
    }

    internal void Update(float seconds)
    {
        float t = delay <= 0 ? 1 : Mathf.Clamp(seconds / delay, 0, 1);
        float h = Mathf.Max(0, seconds - delay);
        progress = t * (.26f + .74f * t);
        float appear = Mathf.SmoothStep(0, .28f, t);
        float fade = 1 - Mathf.SmoothStep(.035f, .19f, h);
        var center = Vector2.Up * (43 + 400 * (1 - progress) - 14 * (1 - fade));
        hammer.Position = center;
        hammer.SelfModulate = new Color(1, 1, 1, appear * fade * .86f);
        trail.Position = center;
        opacity = .56f * appear * (1 - Mathf.SmoothStep(0, .11f, h));
        trail.QueueRedraw();
    }
}
