using System;
using Godot;

namespace StS2Mod.ScholarCode.Vfx;

/// <summary>Split the projected orbits at the plane of the character. All timing is visual.</summary>
internal sealed partial class AllKnowingOrbit : Node2D
{
    private const string ShaderCode = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform bool front;
        uniform vec3 azure;
        uniform vec3 violet;
        uniform vec3 moon;
        uniform float phase;

        // Coordinates are in the tilted plane, with positive y towards the viewer.
        vec2 inner_plane(vec2 p) {
            return mat2(vec2(0.990216,-0.139543),vec2(0.139543,0.990216))*p;
        }

        vec4 orbit(vec2 p,vec2 radii,vec3 light,vec3 satellite,float intensity) {
            vec2 q=p/radii;
            float d=abs(dot(q,q)-1.0)/max(0.0001,2.0*length(q/radii));
            if(d>10.0) return vec4(0.0);
            float side=smoothstep(-0.65,0.65,p.y);
            float mask=front ? side : 1.0-side;
            vec2 dir=satellite.xy/radii;
            float wake=smoothstep(0.62,1.0,dot(q,dir))*smoothstep(-0.035,0.12,q.x*dir.y-q.y*dir.x);
            float core=1.0-smoothstep(0.22,1.21,d);
            float glow=1.0-smoothstep(0.0,9.0,d);
            float alpha=mask*intensity*(0.73*core+0.20*glow*glow+0.32*wake*glow);
            return vec4(mix(light*0.73,light,core)+vec3(0.23*wake),min(0.94,alpha));
        }

        vec4 over(vec4 a,vec4 b) {
            float w=a.a*(1.0-b.a);
            return vec4((w*a.rgb+b.a*b.rgb)/max(0.00001,w+b.a),w+b.a);
        }

        vec4 world(vec4 bg,vec2 p,vec3 pos,float radius,vec3 shade,vec3 light,bool rings) {
            if(front!=(pos.z>=0.0)) return bg;
            vec2 v=(p-pos.xy)/(radius*(1.0+0.13*pos.z));
            float r=length(v);
            if(r>2.9) return bg;
            float aura=1.0-smoothstep(0.65,2.9,r);
            vec4 c=over(bg,vec4(light,aura*aura*0.5));
            if(r<1.12) {
                float z=sqrt(max(0.0,1.0-r*r));
                float lambert=dot(vec3(v,z),vec3(-0.37,-0.78,0.50));
                float latitude=v.y+0.38*v.x+0.19*z;
                float clouds=0.07*sin(14.0*latitude+sin(6.0*latitude+phase+v.x));
                vec3 body=mix(shade,light,clamp(lambert*0.66+0.36+clouds,0.0,1.0));
                body+=vec3(0.38,0.36,0.28)*smoothstep(0.72,1.0,lambert);
                body=mix(body,vec3(0.69,0.91,1.0),0.81*smoothstep(0.79,1.0,r));
                c=over(c,vec4(body,1.0-smoothstep(0.94,1.08,r)));
            }
            if(rings) {
                vec2 a=mat2(vec2(0.93,-0.368),vec2(0.368,0.93))*v;
                float belt=abs(length(a*vec2(0.61,2.55))-1.0);
                if(a.y>0.0 || r>1.0)
                    c=over(c,vec4(0.8,0.85,1.0,0.90*(1.0-smoothstep(0.055,0.23,belt))));
            }
            return c;
        }

        vec4 glint(vec4 bg,vec2 p,vec2 pos,float k) {
            if(front!=(pos.y>=0.0)) return bg;
            vec2 v=abs(p-pos)/k;
            float d=v.x+v.y*0.71+v.x*v.y*12.0;
            return over(bg,vec4(0.88,0.98,1.0,1.0-smoothstep(0.3,1.08,d)));
        }

        void fragment(){
            vec2 p=(UV-0.5)*vec2(416.0,200.0);
            vec4 c=orbit(p,vec2(174.0,55.0),vec3(0.58,0.87,1.0),azure,1.0);
            c=over(c,orbit(inner_plane(p),vec2(136.0,36.0),vec3(0.48,0.67,1.0),violet,0.72));
            c=glint(c,p,vec2(47.0,52.94),4.0+1.3*sin(phase*2.1));
            c=glint(c,p,vec2(-141.0,32.22),2.7+sin(phase*2.9));
            c=glint(c,p,vec2(118.0,-40.42),3.5+sin(phase*2.5));
            c=glint(c,p,vec2(-159.0,-22.35),3.1+sin(phase*1.7));
            c=world(c,p,moon,4.8,vec3(0.22,0.43,0.69),vec3(0.84,0.98,1.0),false);
            c=world(c,inner_plane(p),violet,8.7,vec3(0.24,0.14,0.53),vec3(0.74,0.66,1.0),false);
            c=world(c,p,azure,12.2,vec3(0.085,0.16,0.48),vec3(0.39,0.84,1.0),true);
            COLOR=vec4(c.rgb,c.a*COLOR.a);
        }
        """;

    private static Shader? _shader;
    private static GradientTexture2D? _quad;
    private static readonly StringName Azure = "azure", Violet = "violet", Moon = "moon", Phase = "phase";
    private Sprite2D _rear = null!;
    private readonly ShaderMaterial[] _layers = new ShaderMaterial[2];
    private Func<bool> _alive = null!;
    private double _seconds;
    private float _alpha;
    private bool _stopping;

    internal static AllKnowingOrbit Attach(Node2D visuals, Vector2 center, Func<bool> alive)
    {
        var orbit = new AllKnowingOrbit { Name = "AllKnowingOrbit", Position = center, _alive = alive };
        _shader ??= new Shader { Code = ShaderCode };
        _quad ??= new GradientTexture2D { Width = 4, Height = 4, Gradient = new Gradient() };
        for (int i = 0; i < 2; i++)
        {
            var material = new ShaderMaterial { Shader = _shader };
            material.SetShaderParameter("front", i == 1);
            orbit._layers[i] = material;
            var layer = new Sprite2D
            {
                Texture = _quad, Material = material, Rotation = -0.34f,
                Scale = new Vector2(104, 50), Visible = false
            };
            if (i == 0)
            {
                orbit._rear = layer;
                visuals.AddChild(layer);
                visuals.MoveChild(layer, 0);
            }
            else orbit.AddChild(layer);
        }
        visuals.AddChild(orbit);
        return orbit;
    }

    internal void Stop() => _stopping = true;

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_rear) && !_rear.IsQueuedForDeletion()) _rear.QueueFree();
    }

    public override void _Process(double delta)
    {
        if (!GodotObject.IsInstanceValid(_rear)) { QueueFree(); return; }
        if (!_alive()) _stopping = true;
        _alpha = Mathf.MoveToward(_alpha, _stopping ? 0 : 1, (float)delta * (_stopping ? 3f : 1.7f));
        if (_stopping && _alpha <= 0) { QueueFree(); return; }
        _seconds += delta;
        float t = (float)_seconds;
        float fade = Mathf.SmoothStep(0, 1, _alpha);
        float zoom = 1f - 0.31f * (1f - fade);
        var origin = Position + Vector2.Up * (3.5f * Mathf.Sin(t * 2.1f));
        var near = GetChild<Sprite2D>(0);
        near.Position = origin - Position;
        _rear.Position = origin;
        near.Visible = _rear.Visible = true;
        near.Scale = _rear.Scale = new Vector2(104, 50) * zoom;
        near.Modulate = _rear.Modulate = new Color(1, 1, 1, fade);
        Vector3 blue = Project(t * 0.92f + 2.42f, 174, 55);
        Vector3 purple = Project(t * 1.36f - 0.28f, 136, 36);
        Vector3 small = Project(t * 0.92f + 5.66f, 174, 55);
        foreach (var layer in _layers)
        {
            layer.SetShaderParameter(Azure, blue);
            layer.SetShaderParameter(Violet, purple);
            layer.SetShaderParameter(Moon, small);
            layer.SetShaderParameter(Phase, t);
        }
    }

    private static Vector3 Project(float angle, float radius, float depth)
    {
        float z = Mathf.Sin(angle);
        return new Vector3(radius * Mathf.Cos(angle), depth * z, z);
    }
}

