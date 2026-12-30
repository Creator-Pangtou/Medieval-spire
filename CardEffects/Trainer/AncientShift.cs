using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace MedievalSpire.CardEffects.Trainer;

// Keep a visual copy of the old skeleton only. AncientForm owns the live model and RNG.
internal sealed class AncientShift
{
    static readonly Dictionary<Node2D, AncientShift> Active = new();
    readonly Node2D body;
    readonly Resource? previous;
    readonly Transform2D oldTransform;
    readonly Vector2 start;
    Vector2 scale, position;
    Color color;
    Node2D? ghost;
    Sprite2D? shell;
    bool finished;

    AncientShift(Node2D sprite)
    {
        body = sprite;
        oldTransform = sprite.GlobalTransform;
        start = sprite.GlobalPosition;
        previous = sprite.HasMethod("get_skeleton_data_res")
            ? sprite.Call("get_skeleton_data_res").AsGodotObject() as Resource : null;
    }

    internal static AncientShift? Capture(Creature pet)
    {
        try
        {
            if (!Bootstrap.Enabled || NCombatRoom.Instance?.GetCreatureNode(pet) is not { } node ||
                node.Visuals.GetNodeOrNull<Node2D>("%Visuals") is not { } sprite ||
                !sprite.IsInsideTree() || !sprite.IsClass("SpineSprite")) return null;
            if (Active.TryGetValue(sprite,out var prior)) prior.Stop();
            return new AncientShift(sprite);
        }
        catch (Exception e) { GD.PushWarning("[AncientShift] " + e.Message); return null; }
    }

    internal void Reveal(string id)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(body) || !body.IsInsideTree() ||
                body.GetMeta("ancient_form","").AsString() != id || NCombatRoom.Instance is not { } room) return;
            if (Active.TryGetValue(body,out var prior)) prior.Stop();
            scale = body.Scale;
            position = body.Position;
            color = body.Modulate;
            var end = body.GlobalPosition;
            var layer = room.CombatVfxContainer;
            shell = PrideCue.Sheet(PrideCue.Shell());
            shell.Scale = Vector2.One * (460f/352);
            if (previous != null)
            {
                ghost = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
                ghost.Call("set_skeleton_data_res",previous);
                layer.AddChild(ghost);
                ghost.GlobalTransform = oldTransform;
                ghost.Call("get_animation_state").AsGodotObject()?.Call("set_animation","idle_loop",true,0);
            }
            layer.AddChild(shell);
            Active[body] = this;
            body.TreeExiting += Stop;
            shell.TreeExiting += Stop;
            void Step(float t)
            {
                if (finished) return;
                try
                {
                    if (!body.IsInsideTree() || body.GetMeta("ancient_form","").AsString() != id)
                    { Stop(); return; }
                    float rise = PrideCue.Ease((t-.35f)/.4f);
                    var feet = start.Lerp(end,PrideCue.Ease((t-.27f)/.54f));
                    if (ghost != null)
                    {
                        float fold = PrideCue.Ease((t-.08f)/.36f);
                        ghost.GlobalPosition = feet;
                        ghost.GlobalScale = oldTransform.Scale * new Vector2(1-.23f*fold,1-.36f*fold);
                        ghost.Modulate = new Color(1,1-.26f*fold,1-.5f*fold,1-PrideCue.Ease((t-.26f)/.19f));
                    }
                    bool heavy = id == "diplodocus";
                    float x = heavy ? .67f : .45f;
                    body.Scale = scale * new Vector2(x+(1-x)*rise,.52f+.48f*rise);
                    body.GlobalPosition = feet - Vector2.Down*(heavy ? 112*Mathf.Sin(Mathf.Pi*rise) : 0);
                    float reveal = PrideCue.Ease((t-.333f)/.153f);
                    body.Modulate = color * new Color(1,1,1,ghost == null ? 1 : reveal);
                    shell.GlobalPosition = feet - new Vector2(0,126);
                    shell.Frame = Mathf.RoundToInt(35*t);
                }
                catch (Exception e) { GD.PushWarning("[AncientShift] " + e.Message); Stop(); }
            }
            Step(0);
            if (finished) return;
            var tween = shell.CreateTween();
            tween.TweenMethod(Callable.From<float>(Step),0f,1f,PrideCue.Fast ? .74f : 1.18f);
            tween.TweenCallback(Callable.From(Stop));
        }
        catch (Exception e) { GD.PushWarning("[AncientShift] " + e.Message); Stop(); }
    }

    void Stop()
    {
        if (finished) return;
        finished = true;
        if (Active.TryGetValue(body,out var owner) && owner == this)
        {
            Active.Remove(body);
            if (GodotObject.IsInstanceValid(body))
            {
                body.TreeExiting -= Stop;
                body.Scale = scale;
                body.Position = position;
                body.Modulate = color;
            }
        }
        if (GodotObject.IsInstanceValid(ghost)) ghost!.QueueFree();
        if (GodotObject.IsInstanceValid(shell))
        {
            shell!.TreeExiting -= Stop;
            if (!shell.IsQueuedForDeletion()) shell.QueueFree();
        }
    }
}
