using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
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
        var size = layer.GetViewportRect().Size;
        unit = size.Y/720;
        width = size.X/unit;
        origins = victims.Select(v=>v.Center/unit).ToArray();
        radius = all ? 134 : 107;
        float mid = (origins.Min(p=>p.X)+origins.Max(p=>p.X))*.5f;
        float margin = Math.Min(radius*1.35f,width*.48f);
        hole = new Vector2(Math.Clamp(mid,margin,width-margin),
            Math.Clamp(victims.Min(v=>v.Top)/unit-radius-35,radius*1.31f,232));
        layer.Draw += Draw;
        layer.TreeExiting += () => { if (!released && !arrived) foreach (var v in victims) v.Restore(); };
        var tween = layer.CreateTween();
        var update = Callable.From<float>(Frame);
        tween.TweenMethod(update,0f,1f,duration);
        tween.TweenMethod(update,1f,FinalityArt.End,duration*(FinalityArt.End-1));
        tween.TweenCallback(Callable.From(layer.QueueFree));
    }

    private void Frame(float t)
    {
        if (!GodotObject.IsInstanceValid(layer) || layer.IsQueuedForDeletion()) return;
        try
        {
            time = Math.Max(time,t);
            if (!released && !arrived)
                for (int i=0;i<origins.Length;i++)
                    victims[i].Pull(FinalityArt.Pull(origins[i],hole,time),unit);
            layer.QueueRedraw();
        }
        catch (Exception e) { GD.PushWarning("[Finality] " + e.Message); Abort(); }
    }

    // Arc strips have two shared tips and two edges traversed in opposite directions.
    // Supply the triangles directly: near collapse Godot cannot triangulate tiny polygons.
    private readonly Dictionary<int, int[]> faces = new();
    private void DrawShape(Vector2[] points, Color color)
    {
        int n = points.Length;
        if (color.A <= .001f) return;
        if (!faces.TryGetValue(n, out var indices))
        {
            if (n == 3) indices = [0,1,2];
            else if (n == 4) indices = [0,1,3, 1,2,3];
            else
            {
                indices = new int[(n-2)*3];
                int k = 0;
                for (int i=0; i<n/2; i++)
                {
                    int inner = (n-i)%n, next = n-i-1;
                    if (i>0)
                    {
                        indices[k++] = i; indices[k++] = i+1; indices[k++] = inner;
                    }
                    if (i+1<n/2)
                    {
                        indices[k++] = i+1; indices[k++] = next; indices[k++] = inner;
                    }
                }
            }
            faces[n] = indices;
        }
        RenderingServer.CanvasItemAddTriangleArray(layer.GetCanvasItem(), indices, points, [color]);
    }

    private void Draw()
    {
        try
        {
            var transform = new Transform2D(0,Vector2.Zero).Scaled(Vector2.One*unit);
            layer.DrawSetTransformMatrix(layer.GetGlobalTransformWithCanvas().AffineInverse()*transform);
            FinalityArt.Draw(time,width,hole,radius,origins,
                (p,r,c)=>layer.DrawCircle(p,r,c,true,-1,true),
                DrawShape);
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
