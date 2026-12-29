using System;
using Godot;

namespace StS2Mod.ScholarCode.Vfx;

/// <summary>聚能。绑定学者的施法序列，不依赖游戏随机数和战斗计时。</summary>
internal sealed partial class ConcentrationVfx : Node2D
{
    // 960 × 720 施法帧上的宝珠中心。
    private static readonly Vector2[] Tips =
    [
        new(302,106),new(304,106),new(307,105),new(314,101),new(315,100),new(317,99),
        new(321,99),new(327,96),new(329,96),new(331,96),new(333,96),new(339,92),
        new(338,92),new(339,92),new(336,89),new(333,88),new(332,88),new(326,89),
        new(316,84),new(309,89),new(304,91),new(302,92),new(292,93),new(289,97),
        new(287,98),new(284,100),new(281,105),new(280,107),new(279,108),new(280,110),
        new(282,113),new(282,113),new(283,113),new(283,112),new(287,112),new(290,112),
        new(291,112),new(293,110),new(298,107),new(299,106),new(301,106),new(302,107)
    ];

    private static readonly Color Blue = new(.13f,.44f,1f);
    private static readonly Color Violet = new(.54f,.16f,1f);
    private static readonly Color Ice = new(.54f,.86f,1f);
    private Sprite2D _sprite = null!;
    private Func<Vector2?> _orb = null!;
    private Func<int?> _frame = null!;
    private float _speed, _time;
    private int _last = -1;
    private GradientTexture2D _light = null!;
    private readonly Vector2[] _strip = new Vector2[30];

    internal static void Attach(Sprite2D sprite, Func<int?> frame, Func<Vector2?> orb, bool fast)
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return;
        var fx = new ConcentrationVfx
        {
            _sprite = sprite, _frame = frame, _orb = orb, _speed = fast ? 1.65f : 1f,
            ZIndex = 2, ProcessPriority = 10,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };
        sprite.AddChild(fx);
    }

    public override void _Ready()
    {
        _light = new GradientTexture2D
        {
            Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new(.5f,.5f), FillTo = new(1f,.5f),
            Gradient = new Gradient
            {
                Offsets = [0f,.15f,.4f,.72f,1f],
                Colors = [Colors.White, new(1,1,1,.8f), new(1,1,1,.34f), new(1,1,1,.062f), new(1,1,1,0)]
            }
        };
        _Process(0);
    }

    public override void _Process(double delta)
    {
        if (_frame() is not int frame || frame < _last || frame * _speed >= 36 || frame >= Tips.Length)
        {
            Visible = false;
            QueueFree();
            return;
        }
        Vector2? orb = _orb();
        if (orb.HasValue) Position = orb.Value;
        if (frame == _last) return;
        _last = frame;
        _time = frame * _speed;
        if (orb.HasValue)
        {
            Scale = new Vector2(_sprite.FlipH ? -1 : 1, _sprite.FlipV ? -1 : 1);
            QueueRedraw();
            return;
        }
        var rect = _sprite.GetRect();
        var scale = rect.Size / new Vector2(960,720);
        if (_sprite.FlipH) scale.X *= -1;
        if (_sprite.FlipV) scale.Y *= -1;
        Scale = scale;
        Position = rect.GetCenter() + (Tips[frame] - new Vector2(480,360)) * scale;
        QueueRedraw();
    }

    private static float Ramp(float t) => Mathf.SmoothStep(0, 1, t);
    private void Glow(Vector2 p, float r, Color color, float a)
    {
        if (a <= .001f) return;
        DrawTextureRect(_light, new Rect2(p - Vector2.One*r, Vector2.One*(2*r)), false, new Color(color,a));
    }

    private void Spark(Vector2 p, float size, float tilt, Color color, float a)
    {
        var x = Vector2.FromAngle(tilt) * size;
        var y = x.Orthogonal() * .66f;
        for (int i = 0; i < 2; i++)
        {
            DrawColoredPolygon([p-x,p+y*.135f,p+x,p-y*.135f],new Color(color,a));
            (x,y) = (y,x);
        }
    }

    // 拖尾与粒子使用同一条向心曲线。起点缓慢漂移，接近杖芯时加速收束。
    private static Vector2 PathAt(int i, float u)
    {
        float r = (1-u*u) * (260 + i*71%156);
        float angle = i*2.4f + u*(1.25f + .18f*(i%5)) + .58f*u*u;
        return new Vector2(Mathf.Cos(angle)*r, Mathf.Sin(angle)*r*.74f).Rotated(-.36f);
    }

    public override void _Draw()
    {
        float t = _time;
        float charge = Ramp(t/18f) * (1-Ramp((t-19)/17f));
        float flash = Ramp((t-15)/4f) * (1-Ramp((t-19)/6f));
        Glow(default,290,Violet,.56f*charge);
        Glow(default,160,Blue,.64f*charge);

        for (int i=0;i<13;i++)
        {
            float u = (t-i*7%9)/(11f+i*11%6);
            if (u<=0 || u>=1.19f) continue;
            var color = (i%2==0 ? Violet : Blue);
            float alpha = Ramp(u*3f)*(1-Ramp((u-.84f)/.35f));
            float head = Mathf.Min(1,u);
            float tail = Mathf.Max(0,u-.41f);
            if (head-tail < .015f || alpha < .005f) continue;
            // 尖端各保留一个顶点，避免两侧重合使三角剖分失败。
            _strip[0] = PathAt(i,tail);
            _strip[15] = PathAt(i,head);
            for (int j=1;j<15;j++)
            {
                float k = j/15f;
                float v = Mathf.Lerp(tail,head,k);
                Vector2 p = PathAt(i,v);
                var tangent = (PathAt(i,v+.003f)-p).Normalized();
                var w = tangent.Orthogonal() * (Mathf.Sin(k*Mathf.Pi)*k*(5+i%4));
                _strip[j]=p+w;
                _strip[30-j]=p-w;
            }
            DrawColoredPolygon(_strip,new Color(color,.8f*alpha));
            var pos=PathAt(i,head);
            Glow(pos,53,color,alpha*(1-.72f*head*head));
            Glow(pos,14,Ice,alpha*(1-head*head));
            Spark(pos,12+i%6,-.4f,Ice,alpha*(1-head*head));
        }

        for (int i=0;i<36;i++)
        {
            float u=(t-i*17%15)/(8f+i%6);
            if (u<=0 || u>=1) continue;
            var p=PathAt(i+17,u);
            float a=Mathf.Sin(u*Mathf.Pi);
            Glow(p,17,Blue,a*.7f);
            Spark(p,5+i%7,.22f,i%3==0 ? Violet : Ice,a);
        }

        Glow(default,78,Ice,.29f*charge);
        Glow(default,116,Blue,.51f*flash);
        if (flash>.02f)
        {
            Spark(default,178*flash,-.38f,Ice,flash);
            Spark(default,86*flash,.41f,Violet,flash);
        }
        for(int i=0;i<9;i++)
        {
            float u=(t-18-i%3)/14;
            if(u<=0 || u>=1) continue;
            var p=Vector2.FromAngle(i*2.4f)*(45+(75+i%4*15)*u);
            float a=Mathf.Sin(Mathf.Pi*u)*(1-u);
            Glow(p,24,Violet,a);
            Spark(p,14,.25f,Ice,a);
        }
    }
}

