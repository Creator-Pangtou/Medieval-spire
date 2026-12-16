using System;
using Godot;

namespace StS2Mod.StS2ModCode.Scenes;

internal sealed partial class ScholarSky : Node2D
{
    // Open sky in the same 1000 x 562 coordinates as the Spine selection rig.
    // Split the silhouette at the staff and hat so even the star highlights pass behind them.
    private static readonly Vector2[][] Windows =
    [
        [
            new(0,0),new(227,0),new(237,40),new(216,82),new(255,71),new(267,81),
            new(256,110),new(254,142),new(261,171),new(270,190),new(262,216),
            new(262,240),new(236,242),new(210,253),new(241,252),new(267,265),
            new(286,282),new(305,303),new(298,303),new(287,321),new(290,346),
            new(302,368),new(276,359),new(239,324),new(208,305),new(174,299),
            new(139,311),new(173,312),new(202,330),new(226,366),new(231,379),
            new(209,376),new(173,362),new(140,362),new(111,374),new(0,392)
        ],
        [
            new(232,0),new(485,0),new(466,52),new(457,100),new(475,130),
            new(503,153),new(515,97),new(541,34),new(558,5),new(557,94),
            new(541,129),new(521,153),new(520,170),new(381,239),new(392,214),
            new(410,173),new(413,148),new(433,110),new(439,77),new(425,61),
            new(406,55),new(378,62),new(354,42),new(325,30),new(287,27),new(295,18),new(263,21)
        ],
        [
            new(328,230),new(361,227),new(377,246),new(395,276),new(408,303),
            new(393,333),new(363,322),new(345,285)
        ],
        [
            new(660,0),new(1000,0),new(1000,248),new(979,244),new(978,239),
            new(962,247),new(965,229),new(939,256),new(924,285),new(916,312),
            new(884,288),new(849,277),new(815,273),new(798,310),new(775,306),
            new(786,277),new(782,245),new(848,205),new(912,155),new(956,101),
            new(967,64),new(959,42),new(925,35),new(864,34),new(804,42),
            new(734,66),new(706,35)
        ]
    ];

    // Dry, broken edges and broad facets echo the painted brass on the staff.
    private const string Code = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform float phase;
        const vec3 brass = vec3(.89,.65,.43);
        const vec3 lilac = vec3(.73,.57,.77);
        float grain(vec2 v) {
            vec3 p = fract(vec3(v.xyx) * vec3(.1031,.1030,.0973));
            p += dot(p, p.yzx+33.33);
            return fract((p.x+p.y)*p.z);
        }
        vec4 arc(vec2 p, vec2 axes, vec3 pigment, float a, float size, float strength) {
            vec2 q = p/axes;
            vec2 dir = vec2(cos(a),sin(a));
            float dist = (dot(q,q)-1.0)/max(.0001,2.0*length(q/axes));
            float paper = grain(floor(p*vec2(.37,.73)));
            float wash = .5+.28*sin(12.0*q.x+4.0*q.y)+.22*cos(23.0*q.x-9.0*q.y);
            float edge = abs(dist+.48*(paper-.5)+.28*sin(.21*p.x+.17*p.y));
            float width = .27+.72*wash;
            float paint = 1.0-smoothstep(width*.24,width+.59,edge);
            float echo = (1.0-smoothstep(.05,1.13,abs(dist-3.1)))*smoothstep(.54,.91,wash);
            float along = dot(q,dir);
            float wake = smoothstep(.74,1.0,abs(along));
            float alpha = strength*((.20+.27*wash+.09*paper+.17*wake)*paint+.18*echo+
                         .07*wake*(1.0-smoothstep(0.0,8.0,edge)));
            vec3 color = mix(pigment*.79,pigment,step(-.14,dist));
            // A small four-point inlay, like the staff finial.
            vec2 v = p-axes*dir*(along > 0.0 ? 1.0 : -1.0);
            float radius = along > 0.0 ? size : size*.65;
            v = mat2(vec2(.966,.259),vec2(-.259,.966))*v;
            vec2 u = abs(v)/vec2(radius*.68,radius);
            float cut = max(u.x,u.y)+2.65*min(u.x,u.y);
            float star = 1.0-smoothstep(.84,1.16,cut);
            vec3 facet = mix(pigment*.78,vec3(1.0,.87,.65),step(0.0,v.x*v.y));
            float glow = 1.0-smoothstep(.0,2.8,length(v)/radius);
            return vec4(mix(color,facet,star),max(alpha,max(.84*star,.19*glow*glow)));
        }
        void fragment() {
            vec2 p=(UV-.5)*vec2(928.0,448.0);
            vec4 a=arc(p,vec2(397.0,121.0),brass,phase+2.69,7.5,1.0);
            vec2 r=mat2(vec2(.99,-.141),vec2(.141,.99))*p;
            vec4 b=arc(r,vec2(319.0,83.0),lilac,phase*1.5+3.52,4.9,.83);
            vec4 ink = a.a>b.a ? a : b;
            COLOR = vec4(ink.rgb,ink.a*COLOR.a);
        }
        """;

    private readonly ShaderMaterial _material = new();
    private static readonly StringName Phase = "phase";
    private double _elapsed;

    public override void _Ready()
    {
        _material.Shader = new Shader { Code = Code };
        var white = new GradientTexture2D { Width = 4, Height = 4, Gradient = new Gradient() };
        foreach (var sky in Windows)
        {
            AddChild(new Polygon2D
            {
                Polygon = sky, Texture = white, Material = _material,
                UV = Array.ConvertAll(sky, p => new Vector2(2, 2) +
                    (p - new Vector2(500, 176)).Rotated(.075f) / new Vector2(232, 112))
            });
        }
    }

    public override void _Process(double delta)
    {
        _elapsed = (_elapsed + delta) % 48;
        _material.SetShaderParameter(Phase, (float)(_elapsed * Math.Tau / 24));
    }
}

