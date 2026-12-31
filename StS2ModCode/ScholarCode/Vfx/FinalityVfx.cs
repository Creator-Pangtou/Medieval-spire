using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace StS2Mod.ScholarCode.Vfx;

internal sealed class FinalityVfx : IDisposable
{
    private sealed class Victim(Creature enemy, NCreature node)
    {
        private readonly NCreatureVisuals body = node.Visuals;
        private readonly Transform2D original = node.Visuals.Transform;
        private readonly Color tint = node.Modulate;
        private readonly Vector2 anchor = node.Visuals.ToLocal(node.VfxSpawnPosition);
        private bool restored;
        internal readonly Vector2 Center = node.GetCanvasTransform() * node.VfxSpawnPosition;
        internal readonly float Top = (node.GetCanvasTransform() * node.GetTopOfHitbox()).Y;

        internal void Pull(FinalityArt.Pose pose, float unit)
        {
            if (restored || !GodotObject.IsInstanceValid(body) || !body.IsInsideTree()) return;
            var parent = body.GetGlobalTransformWithCanvas() * body.Transform.AffineInverse();
            var local = original;
            local.X = original.X.Rotated(pose.Angle)*pose.Scale;
            local.Y = original.Y.Rotated(pose.Angle)*pose.Scale;
            local.Origin = parent.AffineInverse()*(pose.Center*unit) - local.BasisXform(anchor);
            body.Transform = local;
            node.Modulate = new Color(tint, tint.A*pose.Alpha);
        }

        internal void Restore()
        {
            if (restored) return;
            restored = true;
            if (GodotObject.IsInstanceValid(body)) body.Transform = original;
            if (GodotObject.IsInstanceValid(node)) node.Modulate = tint;
        }

        internal async Task Release()
        {
            // Leave the vanilla death animation running invisibly. Restore revivable enemies.
            try
            {
                if (!enemy.IsAlive && GodotObject.IsInstanceValid(node) && node.DeathAnimationTask is { } death)
                    await death;
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { GD.PushWarning("[Finality] " + e.Message); }
            finally
            {
                if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) Restore();
            }
        }
    }

    private readonly Node2D layer = new() { Name = "FinalityVortex", ZIndex = 12 };
    private readonly List<Victim> victims = new();
    private Vector2[] origins = [];
    private Vector2 hole;
    private float unit, width, radius, time;
    private bool released, arrived;
    private Control? scene;
    private Vector2 sceneOrigin;
    private float rumbleAt;
    private Vector2 ShakeOffset => GodotObject.IsInstanceValid(scene)
        ? scene!.GetGlobalTransformWithCanvas().Origin - sceneOrigin : Vector2.Zero;

    internal static async Task<FinalityVfx?> Begin(IReadOnlyList<Creature> targets, bool all)
    {
        if (targets.Count == 0) return null;
        FinalityVfx? effect = null;
        try
        {
            var mode = SaveManager.Instance.PrefsSave.FastMode;
            if (mode == FastModeType.Instant) return null;
            if (global::MedievalSpire.CardEffects.Bootstrap.Enabled && NCombatRoom.Instance is { } room && room.CombatVfxContainer.IsInsideTree())
            {
                FinalityArt.Prepare();
                effect = new FinalityVfx();
                effect.Start(room, targets, all, mode == FastModeType.Fast ? FinalityArt.Fast : FinalityArt.Normal);
            }
        }
        catch (Exception e)
        {
            GD.PushWarning("[Finality] " + e.Message);
            effect?.Abort();
            effect = null;
        }

        // Simulation never depends on the presence of a local monster sprite or an animation callback.
        try
        {
            await Cmd.CustomScaledWait(FinalityArt.Fast, FinalityArt.Normal);
            effect?.Frame(1);
            if (effect != null) effect.arrived = true;
            return effect;
        }
        catch
        {
            effect?.Abort();
            throw;
        }
    }

    private void Start(NCombatRoom room, IReadOnlyList<Creature> targets, bool all, float duration)
    {
        foreach (var target in targets)
            if (room.GetCreatureNode(target) is { } node && node.IsInsideTree())
                victims.Add(new Victim(target, node));
        if (victims.Count == 0) { layer.Free(); return; }

        room.CombatVfxContainer.AddChild(layer);
        scene = room.SceneContainer;
        sceneOrigin = scene.GetGlobalTransformWithCanvas().Origin;
        rumbleAt = duration == FinalityArt.Fast ? .74f : .59f;
        var size = layer.GetViewportRect().Size;
        unit = size.Y/720;
        width = size.X/unit;
        origins = victims.Select(v=>v.Center/unit).ToArray();
        radius = all ? 134 : 107;
        float mid = (origins.Min(p=>p.X)+origins.Max(p=>p.X))*.5f;
        float margin = Math.Min(radius*1.35f,width*.48f);
        hole = new Vector2(Math.Clamp(mid,margin,width-margin),
            Math.Clamp(victims.Min(v=>v.Top)/unit-radius-35,radius*1.31f,232));
        StartAir();
        layer.Draw += Draw;
        layer.TreeExiting += () => { if (!released && !arrived) foreach (var v in victims) v.Restore(); };
        var tween = layer.CreateTween();
        var update = Callable.From<float>(Frame);
        tween.TweenMethod(update,0f,1f,duration);
        tween.TweenMethod(update,1f,FinalityArt.End,duration*(FinalityArt.End-1));
        tween.TweenCallback(Callable.From(layer.QueueFree));
        PlayVortexSound(room, duration == FinalityArt.Fast);
    }

    private static AudioStreamWav? normalSound, fastSound;

    // Both mixes land on the collapse shake at phase 1.035. Keep the tail independent of the drawing layer.
    private static void PlayVortexSound(NCombatRoom room, bool fast)
    {
        AudioStreamPlayer? player = null;
        try
        {
            ref AudioStreamWav? sound = ref (fast ? ref fastSound : ref normalSound);
            if (!GodotObject.IsInstanceValid(sound))
            {
                string file = fast ? "finality-fast.wav" : "finality.wav";
                using var stream = typeof(FinalityVfx).Assembly.GetManifestResourceStream(
                    "MedievalSpire.CardEffects." + file) ?? throw new InvalidOperationException(file);
                var bytes = new byte[stream.Length];
                stream.ReadExactly(bytes);
                sound = AudioStreamWav.LoadFromBuffer(bytes) ?? throw new InvalidOperationException(file);
            }

            player = new AudioStreamPlayer { Stream = sound, Bus = "SFX", VolumeDb = -5f };
            room.CombatVfxContainer.AddChild(player);
            player.Finished += player.QueueFree;
            player.Play();
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(player)) player!.QueueFree();
            GD.PushWarning("[Finality] Sound: " + e.Message);
        }
    }

    // Sample the battlefield before the vortex is drawn. The core and foreground sparks stay sharp.
    private static Shader? refraction;
    private ShaderMaterial? airMaterial;
    private Node2D? airLayer;
    private const string AirCode = """
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D scene_copy : hint_screen_texture, repeat_disable, filter_linear;
uniform float phase;
uniform float power;
uniform vec2 center;
uniform float radius;
void fragment() {
    vec2 view = vec2(720.0 * SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x,720.0);
    vec2 pos = SCREEN_UV * view;
    vec2 p = pos-center;
    float r = max(length(p),0.001);
    vec2 n = p/r;
    vec2 border = min(pos,view-pos);
    float k = power*smoothstep(0.45*radius,1.2*radius,r)*smoothstep(0.0,42.0,min(border.x,border.y));
    float u = phase*(1.0+0.48*phase);
    float wave = 0.032*r+21.0*u+1.45*sin(n.x*7.0+n.y*4.0+3.0*u);
    float v = sin(wave)*0.68+0.32*sin(0.059*r+34.0*u+4.0*n.y-3.0*n.x);
    float w = sin(wave*0.71+6.0*n.x-9.0*n.y+2.0*u);
    // Sample farther out so the battlefield appears to move toward the singularity.
    vec2 delta = k*((7.0+7.0*phase+5.6*v)*n+(3.0*w-4.0*phase)*vec2(-n.y,n.x));
    COLOR = vec4(texture(scene_copy,SCREEN_UV+delta/view).rgb,smoothstep(0.0,0.035,k));
}
""";

    private void StartAir()
    {
        refraction ??= new Shader { Code = AirCode };
        airMaterial = new ShaderMaterial { Shader = refraction };
        airLayer = new Node2D { Name = "FinalityAir", ShowBehindParent = true, Visible = false };
        layer.AddChild(airLayer);
        airLayer.AddChild(new ColorRect
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = Vector2.Zero,
            Size = new Vector2(width,720),
            Material = airMaterial,
            Color = Colors.Transparent
        });
    }

    private void UpdateAir()
    {
        if (airLayer == null || airMaterial == null) return;
        float power = Mathf.SmoothStep(.075f,.59f,time)*(1-Mathf.SmoothStep(1.01f,1.16f,time));
        airLayer.Visible = power > .001f;
        if (!airLayer.Visible) return;
        var desired = new Transform2D(Vector2.Right*unit,Vector2.Down*unit,Vector2.Zero);
        airLayer.Transform = layer.GetGlobalTransformWithCanvas().AffineInverse()*desired;
        airMaterial.SetShaderParameter("center",hole+ShakeOffset/unit);
        airMaterial.SetShaderParameter("radius",radius);
        airMaterial.SetShaderParameter("phase",time);
        airMaterial.SetShaderParameter("power",power);
    }

    private void Frame(float t)
    {
        if (!GodotObject.IsInstanceValid(layer) || layer.IsQueuedForDeletion()) return;
        try
        {
            if (time < rumbleAt && t >= rumbleAt && t < 1.035f)
                NGame.Instance?.ScreenRumble(ShakeStrength.Weak,
                    rumbleAt > .7f ? ShakeDuration.Short : ShakeDuration.Normal,RumbleStyle.Rumble);
            // Brief counter-pull before the stronger collapse impulse.
            float tugAt = rumbleAt > .7f ? .845f : .826f;
            if (time < tugAt && t >= tugAt && t < 1.035f)
                NGame.Instance?.ScreenShake(ShakeStrength.VeryWeak,ShakeDuration.Short,250f);
            if (time < 1.035f && t >= 1.035f)
                NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,70f);
            time = Math.Max(time,t);
            var offset = ShakeOffset/unit;
            if (!released && !arrived)
                for (int i=0;i<origins.Length;i++)
                    victims[i].Pull(FinalityArt.Pull(origins[i]+offset,hole+offset,time),unit);
            UpdateAir();
            layer.QueueRedraw();
        }
        catch (Exception e) { GD.PushWarning("[Finality] " + e.Message); Abort(); }
    }

    private void Draw()
    {
        try
        {
            var transform = new Transform2D(0,Vector2.Zero).Scaled(Vector2.One*unit);
            transform.Origin = ShakeOffset;
            FinalityArt.Draw(layer,layer.GetGlobalTransformWithCanvas().AffineInverse()*transform,
                time,width,hole,radius,origins);
        }
        catch (Exception e) { GD.PushWarning("[Finality] " + e.Message); Abort(); }
    }

    private void Abort()
    {
        released = true;
        foreach (var v in victims) v.Restore();
        if (GodotObject.IsInstanceValid(layer)) layer.QueueFree();
    }

    public void Dispose()
    {
        if (released) return;
        released = true;
        foreach (var v in victims) _ = v.Release();
    }
}
