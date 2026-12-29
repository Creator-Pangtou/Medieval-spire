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

namespace StS2Mod.ThiefCode.Vfx;

internal sealed class CoinShotVfx(Creature source, Creature target, int count) : IDisposable
{
    private const float Lead = .61f, Gap = .16f;
    private static readonly Dictionary<string,Texture2D> Art = new();
    private static AudioStreamWav? toss, shot;
    private Node2D? layer;
    private Tween? motion;
    private Vector2 origin, goal;
    private float clock;
    private int hits, tossed, fired;
    private bool instant;
    private readonly int scatter = Random.Shared.Next(1000);

    private static byte[] Read(string key)
    {
        using var file = typeof(CoinShotVfx).Assembly.GetManifestResourceStream("ThiefCoin." + key)
            ?? throw new InvalidOperationException(key);
        byte[] bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    private static void Load(string key)
    {
        if (Art.ContainsKey(key)) return;
        using var image = new Image();
        if (image.LoadPngFromBuffer(Read(key+".png")) != Error.Ok) throw new InvalidOperationException(key);
        Art[key] = ImageTexture.CreateFromImage(image);
    }

    private void Start()
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return;
        if (NCombatRoom.Instance?.CombatVfxContainer is not { } parent || !parent.IsInsideTree()
            || source.GetCreatureNode() is not { } caster || target.GetCreatureNode() is not { } enemy) return;
        for (int i=0; i<16; i++) Load("spin"+i);
        foreach (var key in new[]{"aura","spark","streak","chip","shock"}) Load(key);
        toss ??= AudioStreamWav.LoadFromBuffer(Read("toss.wav"));
        shot ??= AudioStreamWav.LoadFromBuffer(Read("shot.wav"));
        layer = new Node2D { Name = "ThiefCoinShot", ZIndex = 5 };
        parent.AddChildSafely(layer);
        if (!layer.IsInsideTree()) { Stop(); return; }
        origin = layer.ToLocal(caster.VfxSpawnPosition);
        goal = layer.ToLocal(enemy.VfxSpawnPosition);
        layer.Draw += Draw;
    }

    private void Draw()
    {
        DrawFrame(clock, count, origin.X, origin.Y, goal.X, goal.Y, scatter,
            (key,x,y,w,h,angle,alpha) =>
            {
                if (alpha <= 0 || w <= 0 || h <= 0) return;
                layer!.DrawSetTransform(new Vector2(x,y),angle);
                layer.DrawTextureRect(Art[key], new Rect2(-w/2,-h/2,w,h),false,
                    new Color(1,1,1,Math.Min(1,alpha)));
            });
    }

    private void Sound(AudioStreamWav stream, float volume)
    {
        var player = new AudioStreamPlayer { Stream = stream, Bus = "SFX", VolumeDb = volume };
        layer!.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    private void Advance(float time)
    {
        clock = time;
        layer!.QueueRedraw();
        // 高速播放一帧可跨过多个发声点，合并同帧音效。
        int launched = Math.Min(count, 1+(int)(time/Gap));
        int shots = Math.Min(count, (int)MathF.Floor((time-.48f)/Gap)+1);
        if (launched > tossed) { tossed = launched; Sound(toss!, instant ? -11 : -4); }
        if (shots > fired) { fired = shots; Sound(shot!, instant ? -9 : -2); }
    }

    private void Animate(float end, float seconds)
    {
        if (motion?.IsValid() == true) motion.Kill();
        motion = layer!.CreateTween();
        motion.TweenMethod(Callable.From<float>(Advance), clock, end, seconds);
    }

    public async Task NextHit()
    {
        int index = hits++;
        float normal = index == 0 ? Lead : Math.Min(Gap, 1.6f / count);
        float fast = normal*.55f;
        try
        {
            count = Math.Max(count, hits);
            if (index == 0) Start();
            if (GodotObject.IsInstanceValid(layer))
            {
                var mode = SaveManager.Instance.PrefsSave.FastMode;
                instant = mode == FastModeType.Instant;
                if (!instant)
                {
                    if (target.GetCreatureNode() is { } enemy) goal = layer!.ToLocal(enemy.VfxSpawnPosition);
                    Animate(Lead + index*Gap, mode == FastModeType.Fast ? fast : normal);
                }
            }
        }
        catch (Exception e)
        {
            Stop();
            MainFile.Logger.Warn($"[CoinShot] {e.Message}");
        }
        await Cmd.CustomScaledWait(fast, normal);
    }

    public void Dispose()
    {
        if (!GodotObject.IsInstanceValid(layer) || !layer!.IsInsideTree()) return;
        // 提前击杀时取消尚未射出的硬币。瞬时模式只回放实际结算段数。
        count = hits;
        float last = Lead + (hits-1)*Gap;
        if (!instant) clock = last;
        Animate(last+.4f, instant ? Math.Min(.85f,last*.55f+.2f) : .4f);
        motion!.TweenInterval(.27f);
        motion.TweenCallback(Callable.From(layer.QueueFree));
    }

    private void Stop()
    {
        if (GodotObject.IsInstanceValid(layer)) layer!.QueueFree();
        layer = null;
    }

    private static void DrawFrame(float t,int total,float ox,float oy,float tx,float ty,int seed,
        Action<string,float,float,float,float,float,float> draw)
    {
        float dir = tx >= ox ? 1 : -1;
        float rise = Math.Clamp(oy*.52f,165,305);
        // 只绘制仍在空中或命中余辉尚未消散的金币。
        int first = Math.Max(0,(int)((t-Lead-.4f)/Gap));
        for (int i=first; i<total && i*Gap<=t; i++)
        {
            float age = t-i*Gap;
            // 视觉随机量在一次出牌中固定，不消耗战斗随机数。相邻金币错开起点与抛射角。
            float phase = seed + i*2.4f;
            float side = MathF.Sin(phase);
            float hand = ox + dir*(38+144*side);
            float startY = oy+44+83*MathF.Cos(phase*1.71f);
            float ax = ox+dir*(101+254*side+68*MathF.Cos(phase*3.3f));
            float peakY = oy-rise*(1+.32f*MathF.Sin(phase*1.93f));
            float bow = dir*59*MathF.Cos(phase*.81f);
            float apex = .81f+.14f*MathF.Sin(phase*2.12f);
            float ArcX(float v) => hand+(ax-hand)*v+bow*4*v*(1-v);
            float ArcY(float v) => peakY+(startY-peakY)*(1-v/apex)*(1-v/apex);
            float ay = ArcY(1);
            float dx = tx-ax, dy = ty-ay;
            float angle = MathF.Atan2(dy,dx);
            if (age<Lead)
            {
                float u = Math.Min(1,age/.48f);
                float p = Math.Max(0,(age-.48f)/.13f);
                float x = ArcX(u)+dx*p;
                float y = ArcY(u)+dy*p;
                float size = (68+14*u-21*p)*Math.Min(1,.48f+age*9);
                if (p>0)
                {
                    float length = MathF.Sqrt(dx*dx+dy*dy)*Math.Min(.62f,p);
                    draw("streak",x-length*MathF.Cos(angle)/2,y-length*MathF.Sin(angle)/2,length,70,angle,1);
                }
                else
                {
                    for(int j=1;j<=6;j++)
                    {
                        float v = u-.036f*j;
                        if(v<0) break;
                        draw("chip",ArcX(v),ArcY(v),5,13,
                            MathF.Atan2(ArcY(v+.01f)-ArcY(v),ArcX(v+.01f)-ArcX(v))+1.57f,.75f-j*.11f);
                    }
                }
                draw("aura",x,y,size*1.8f,size*1.8f,0,.14f+.18f*p);
                int frame = (int)(u*(62+21*MathF.Cos(phase))+p*16+8+side*7)%16;
                draw("spin"+frame,x,y,size,size,dir*(u*.62f-.45f+side*.9f)+p*angle,1);
                float glint = Math.Max(0,1-Math.Abs(u-.98f)*8-p*4);
                draw("spark",x-20,y-21,65,65,.23f,glint*.85f);
                continue;
            }
            float q = (age-Lead)/.39f;
            if (q>=1) continue;
            float fade = (1-q)*(1-q);
            draw("aura",tx,ty,346,346,0,fade);
            draw("shock",tx,ty,75+215*(1-fade),75+215*(1-fade),0,fade*.76f);
            draw("spark",tx,ty,330*fade,251*fade,angle+.21f,fade);
            for (int j=0;j<18;j++)
            {
                float a = j*2.4f+i*1.17f;
                float r = (66+j*73%174)*(1-fade);
                float k = (j%3+1)*4*(1-q);
                draw("chip",tx+MathF.Cos(a)*r,ty+MathF.Sin(a)*r+q*q*104,k,k*3,a+1.57f+q,1-q);
            }
        }
    }
}
