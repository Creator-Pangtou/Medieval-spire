using System;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace MedievalSpire.CardEffects.Trainer;

internal static class WildernessSpirits
{
    static ImageTexture? mark, paw, stag, ward;

    internal static ImageTexture Load(string name, int width, int height)
    {
        using var data = typeof(WildernessSpirits).Assembly.GetManifestResourceStream(
            $"MedievalSpire.CardEffects.{name}.png") ?? throw new FileNotFoundException(name);
        var bytes = new byte[data.Length];
        data.ReadExactly(bytes);
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != width || image.GetHeight() != height)
            throw new InvalidDataException(name);
        return ImageTexture.CreateFromImage(image);
    }

    internal static bool Warm(bool guard)
    {
        if (!Bootstrap.Enabled || NCombatRoom.Instance == null) return false;
        try
        {
            if (guard)
            {
                stag ??= Load("CallStag",2016,2016);
                ward ??= Load("CallWard",1728,1728);
            }
            else
            {
                mark ??= Load("HuntMark",1728,1728);
                paw ??= Load("HuntPrint",200,200);
            }
            return true;
        }
        catch (Exception ex) { GD.PushWarning("[Wilderness] " + ex.Message); return false; }
    }

    static float Ease(float x)
    {
        x = Math.Clamp(x,0f,1f);
        return x*x*(3-2*x);
    }

    static void Frame(Node2D layer, Texture2D art, float phase, Vector2 center, Vector2 size,
        float alpha = 1f, float rotation = 0f, int columns = 6)
    {
        if (phase < 0 || phase > 1 || alpha <= 0) return;
        int index = Mathf.RoundToInt(phase*(columns*columns-1));
        var cell = art.GetSize()/columns;
        var offset = new Vector2(index%columns,index/columns)*cell;
        layer.DrawSetTransform(layer.ToLocal(center),rotation,new Vector2(Mathf.Sign(size.X),1));
        size = size.Abs();
        layer.DrawTextureRectRegion(art,new Rect2(-size*.5f,size),new Rect2(offset,cell),new Color(1,1,1,alpha));
    }

    // Each play owns its layers. The tween never blocks a combat command.
    internal static void Play(Creature source, Creature? prey = null)
    {
        Node2D? back = null, front = null;
        try
        {
            bool guard = prey == null;
            if (NCombatRoom.Instance is not { } room || room.GetCreatureNode(source) is not { } actor ||
                !actor.IsInsideTree() || !Warm(guard)) return;
            var target = prey == null ? actor : room.GetCreatureNode(prey);
            if (target == null || !target.IsInsideTree()) return;
            var start = actor.GetBottomOfHitbox();
            var end = target.GetBottomOfHitbox();
            var focus = target.VfxSpawnPosition;
            float t = 0;
            back = new Node2D();
            front = new Node2D();
            actor.AddChild(back);
            actor.MoveChild(back,actor.Visuals.GetIndex());
            room.CombatVfxContainer.AddChild(front);
            front.TreeExiting += () => { if (GodotObject.IsInstanceValid(back)) back.QueueFree(); };

            back.Draw += () =>
            {
                if (guard)
                {
                    Frame(back,stag!,t,start-new Vector2(20,272),Vector2.One*530);
                    return;
                }
                for (int i=0;i<5;i++)
                {
                    var pos = start.Lerp(end,(i+1)/6f) + new Vector2(0,i%2==0 ? -10 : 10);
                    float alpha = Ease((t-.03f-.073f*i)/.065f)*(1-Ease((t-.37f-.07f*i)/.2f));
                    Frame(back,paw!,i%4/3f,pos,new Vector2(48,70),alpha,(end-start).Angle()+Mathf.Pi/2,2);
                }
            };
            front.Draw += () =>
            {
                if (guard) Frame(front,ward!,t,start-new Vector2(0,137),Vector2.One*510,.78f);
                else
                {
                    Frame(front,mark!,(t-.35f)/.65f,focus,Vector2.One*430);
                }
            };
            bool fast = SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
            var tween = front.CreateTween();
            tween.TweenMethod(Callable.From<float>(phase =>
            {
                if (!GodotObject.IsInstanceValid(back) || !back.IsInsideTree()) { front.QueueFree(); return; }
                t = phase;
                back.QueueRedraw();
                front.QueueRedraw();
            }),0f,1f,guard ? (fast ? .8f : 1.26f) : (fast ? .78f : 1.21f));
            tween.TweenCallback(Callable.From(front.QueueFree));
        }
        catch (Exception ex)
        {
            back?.QueueFree();
            front?.QueueFree();
            GD.PushWarning("[Wilderness] " + ex.Message);
        }
    }
}
