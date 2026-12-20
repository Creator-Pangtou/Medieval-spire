using Godot;

namespace StS2Mod.BardCode.Patches;

internal static class FinaleCrystal
{
    internal const float Period = 1.0f;
    private static Shader? shader;

    // The 74x74 bard crystal has different cuts above and below its widest point.
    private const string Source = """
        shader_type canvas_item;
        uniform float phase = 0.0;
        uniform vec4 violet : source_color;

        float edge(vec2 p, vec2 a, vec2 b) {
            vec2 v = b-a;
            return dot(p-a,normalize(vec2(v.y,-v.x)));
        }
        float crystal(vec2 p, float s) {
            vec2 q = vec2(abs(p.x),p.y)/s;
            vec2 a=vec2(0.,-37.), b=vec2(18.,-17.), c=vec2(24.,2.);
            vec2 d=vec2(18.,16.), e=vec2(0.,37.);
            return s*max(max(edge(q,a,b),edge(q,b,c)),max(edge(q,c,d),edge(q,d,e)));
        }
        void fragment() {
            vec2 p=(UV-0.5)*148.0+vec2(0.5,0.);
            const float arrival = 0.60; // 0.6 seconds into the 1 second loop.
            float t=clamp(phase/arrival,0.,1.);
            float s=1.045+0.60*(1.-t)*(1.-t*t);
            float pulse=smoothstep(0.,0.26,t)*(1.-smoothstep(arrival-0.05,arrival+0.12,phase));
            float hit=exp(-pow(abs(phase-arrival)*12.,2.));
            float d=abs(crystal(p,s));
            float base=abs(crystal(p,1.045));
            float aa=max(0.55,fwidth(p.x)*0.65);
            float core=(1.-smoothstep(1.45-aa,1.45+aa,d))*pulse;
            float rim=(1.-smoothstep(1.7-aa,1.7+aa,base))*(0.77+0.23*hit);
            float glow=0.49*exp(-base/5.)+0.58*pulse*exp(-d/4.);
            vec2 tip=abs(abs(p)-vec2(0.,38.6));
            float spark=hit*exp(-min(length(tip*vec2(0.14,0.88)),length(tip*vec2(0.85,0.20))));
            vec3 col=mix(violet.rgb*vec3(0.8,0.58,1.),violet.rgb,max(core,rim));
            col=mix(col,vec3(1.,0.93,1.),clamp(core*(0.29+0.43*t)+hit*rim*0.7+spark,0.,1.));
            COLOR=vec4(col,clamp(max(core,rim)+glow+spark,0.,1.));
        }
        """;

    internal static ColorRect Create(Control icon, string name, Color violet)
    {
        var material = new ShaderMaterial { Shader = shader ??= new Shader { Code = Source } };
        material.SetShaderParameter("violet", violet);
        var ring = new ColorRect
        {
            Name = name, Material = material, MouseFilter = Control.MouseFilterEnum.Ignore,
            ShowBehindParent = true, Visible = false,
            AnchorLeft = -0.5f, AnchorTop = -0.5f, AnchorRight = 1.5f, AnchorBottom = 1.5f
        };
        icon.AddChild(ring);
        Tween? loop = null;
        ring.VisibilityChanged += () =>
        {
            if (loop is { } previous && GodotObject.IsInstanceValid(previous)) previous.Kill();
            loop = null;
            if (!ring.IsVisibleInTree()) return;
            material.SetShaderParameter("phase", 0f);
            loop = ring.CreateTween().SetLoops();
            loop.TweenProperty(material, "shader_parameter/phase", 1f, Period).From(0f);
        };
        return ring;
    }
}
