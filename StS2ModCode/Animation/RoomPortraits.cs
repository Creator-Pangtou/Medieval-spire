using Godot;

namespace StS2Mod.StS2ModCode.Animation;

internal static class RoomPortraits
{
    private const string Art = "res://StS2Mod/images/character/";
    private static Shader? _fire;

    // Texture-local coordinates keep the fire on the inward side after FlipX.
    // The four original cyan highlights are used as a mask, never as a permanent light.
    private const string FireShader = """
        shader_type canvas_item;
        uniform vec3 flame;
        uniform float strength = 1.0;
        uniform float phase;
        varying vec4 tint;
        void vertex() { tint = COLOR; }
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            float cyan = min(tex.g,tex.b)-tex.r;
            float cool = smoothstep(0.035,0.24,cyan);
            vec3 base = mix(tex.rgb, vec3(tex.r * 0.96, tex.r * 0.92, tex.r * 0.94),smoothstep(0.02,0.10,cyan));
            float edge = 0.0;
            for (int i=1; i<=3; i++) {
                vec2 ray = vec2(1.0,0.33)*TEXTURE_PIXEL_SIZE*float(i)*2.0;
                float alpha = texture(TEXTURE,UV+ray).a * step(UV.x+ray.x,1.0);
                edge += (1.0-alpha)*0.19;
            }
            float pulse = 0.91 + 0.055*sin(5.1*TIME+phase) + 0.035*sin(9.3*TIME+phase);
            float bounce = smoothstep(0.30,0.94,UV.x)*smoothstep(0.02,0.61,UV.y);
            float weight = max(0.70*cool,edge*smoothstep(0.2,0.75,UV.x));
            vec3 lit = mix(base,flame,weight) + 0.12*bounce*flame;
            COLOR = vec4(mix(base,lit,strength*pulse),tex.a)*tint;
        }
        """;

    private static void IgnorePointer(Node node)
    {
        if (node is Control control) control.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var child in node.GetChildren()) IgnorePointer(child);
    }

    internal static void Rest(Node root, int seat, int players, int act)
    {
        var visual = root.GetNodeOrNull<Sprite2D>("ControlRoot/Visuals");
        var hitbox = root.GetNodeOrNull<Control>("%Hitbox");
        var reticle = root.GetNodeOrNull<Control>("%SelectionReticle");
        if (visual?.Texture == null || hitbox == null || reticle == null) return;
        // Centre on the opaque body, not the transparent padding. Units are before the room's 0.5 scale.
        var (centre, width) = visual.Texture.ResourcePath switch
        {
            Art + "bard/rest_site.png" => (426f, 366f),
            Art + "plague_doctor/rest_site.png" => (296f, 368f),
            Art + "scholar/rest_site.png" => (147f, 305f),
            Art + "thief/rest_site.png" => (208f, 362f),
            Art + "paladin/rest_site.png" => (191f, 368f),
            _ => (0f, 0f)
        };
        if (width == 0f) return;

        // A near and a far seat on the same side are only 125 screen pixels apart.
        bool paired = players > seat % 2 + 2;
        float x = paired ? (seat < 2 ? -62f : 42f) : 0f;
        if (paired) width = Mathf.Min(width, 336f);
        visual.Position = new Vector2(x + visual.Texture.GetWidth() * .5f - centre, -47f);
        hitbox.Position = new Vector2(x - width * .5f, -269f);
        hitbox.Size = new Vector2(width, 504f);
        hitbox.MouseFilter = Control.MouseFilterEnum.Stop;

        // BaseLib copies the hitbox mouse filter to the overlaid reticle. Only
        // the original hitbox should receive hover and controller focus.
        IgnorePointer(reticle);
        // BaseLib creates these as siblings of ControlRoot. Vanilla flips only
        // ControlRoot after _Ready, so reflect sibling offsets for the right seats.
        float Facing(Control control) =>
            seat % 2 == 1 && control.GetParent() == root ? -1f : 1f;
        reticle.Position = new Vector2(x * Facing(reticle) - width * .5f, hitbox.Position.Y);
        reticle.Size = hitbox.Size;
        foreach (string name in new[] { "%ThoughtBubbleLeft", "%ThoughtBubbleRight" })
        {
            if (root.GetNodeOrNull<Control>(name) is not { } anchor) continue;
            anchor.MouseFilter = Control.MouseFilterEnum.Ignore;
            anchor.Position = new Vector2(Facing(anchor) * (x + (name.EndsWith("Left") ? -1 : 1) * width * .34f), -234f);
        }

        var material = new ShaderMaterial { Shader = _fire ??= new Shader { Code = FireShader } };
        var color = act switch
        {
            0 => new Color("d3ec55"),
            1 => new Color("ffbe53"),
            _ => new Color("54e5ee")
        };
        material.SetShaderParameter("flame", new Vector3(color.R, color.G, color.B));
        material.SetShaderParameter("phase", seat * 0.77f);
        visual.Material = material;
    }

    internal static void Extinguish(Node root)
    {
        if (_fire != null && root.GetNodeOrNull<Sprite2D>("ControlRoot/Visuals")?.Material is ShaderMaterial mat &&
            mat.Shader == _fire)
            mat.SetShaderParameter("strength", 0f);
    }

    internal static void Shop(Sprite2D visual, int players)
    {
        // Opaque centre, contact line, visible height and width of each shop pose.
        var (centre, feet, height, width) = visual.Texture?.ResourcePath switch
        {
            Art + "store.png" => (685f,1289f,1278f,553f),
            Art + "plague_doctor_store.png" => (621f,1285f,1273f,694f),
            Art + "scholar_store.png" => (535f,1444f,1442f,1077f),
            Art + "thief_store.png" => (601f,1386f,1368f,838f),
            Art + "paladin_store.png" => (577f,1333f,1330f,988f),
            _ => (0f,0f,0f,0f)
        };
        if (height == 0f) return;
        bool floating = visual.Texture!.ResourcePath == Art + "scholar_store.png";
        float scale = (floating ? 408f : 432f) / height;
        if (players > 1) scale = Mathf.Min(scale, 277f / width);
        visual.Scale = Vector2.One * scale;
        visual.Position = (visual.Texture.GetSize() * .5f - new Vector2(centre,feet)) * scale;
        if (floating) visual.Position += Vector2.Up * 24f;
    }
}
