using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace MedievalSpire.CardEffects;

internal static partial class CombatFlourish
{
    internal static void DrainPulse(Creature owner)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (Position(owner,out var p)) Play(Motif.Drain,p,p,0,1,0,0);
        }
        catch (Exception e) { GD.PushWarning("[MassParalysis] " + e.Message); }
    }

    internal static void LockPulse(Creature owner, Creature enemy)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (Position(owner,out var p) && Position(enemy,out var q))
                Play(Motif.Lock,p,q,0,1,0,0);
        }
        catch (Exception e) { GD.PushWarning("[MassParalysis] " + e.Message); }
    }

    // Crop in texture pixels. The outer annulus fades into the moving gold arcs.
    static Polygon2D AuraDisc(Texture2D texture)
    {
        const int steps = 56;
        var points = new Vector2[steps*2];
        var uv = new Vector2[steps*2];
        var colors = new Color[steps*2];
        var faces = new Godot.Collections.Array();
        var inner = new int[steps];
        var size = texture.GetSize();
        float radius = Math.Min(size.X,size.Y)*.495f;
        for (int i=0;i<steps;i++)
        {
            int j=(i+1)%steps;
            var dir=Vector2.FromAngle(MathF.Tau*i/steps);
            inner[i]=i;
            points[i]=dir*58;
            points[i+steps]=dir*92;
            uv[i]=size*.5f+dir*(radius*58/92);
            uv[i+steps]=size*.5f+dir*radius;
            colors[i]=Colors.White;
            colors[i+steps]=new Color(1,1,1,0);
            faces.Add(new int[] {i,i+steps,j+steps,j});
        }
        faces.Add(inner);
        return new Polygon2D { Polygon=points, UV=uv, Texture=texture,
            VertexColors=colors, Polygons=faces, Modulate=Colors.Transparent };
    }

    internal static void AuraFlash(Creature owner, CardModel chosen)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (!Position(owner,out var p) || chosen.Portrait is not { } texture) return;
            p += new Vector2(0,-158);
            var sprite = AuraDisc(texture);
            NCombatRoom.Instance!.CombatVfxContainer.AddChild(sprite);
            sprite.GlobalPosition = p;
            var tween = sprite.CreateTween();
            tween.TweenMethod(Callable.From<float>(t =>
            {
                sprite.Scale = Vector2.One * (.64f + .36f * Math.Min(1,t*5));
                sprite.Modulate = new Color(1,1,1,Math.Min(1,Math.Min(t*6,(1-t)*3)));
            }),0f,1f,Quick ? .493f : .70f);
            tween.TweenCallback(Callable.From(sprite.QueueFree));
            Play(Motif.Halo,p,p,0,1,0,0);
        }
        catch (Exception e) { GD.PushWarning("[HolyNova] " + e.Message); }
    }
}
