using System;
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Cards;
using TrainerMod.Systems;

namespace MedievalSpire.CardEffects.Trainer;

internal static class ArsenalCue
{
    static ImageTexture? heavy, lash, shaft, spark, wolf, ward;

    internal static bool Warm(TrainerCard card)
    {
        try
        {
            if (!Bootstrap.Enabled || NCombatRoom.Instance == null) return false;
            switch (card)
            {
                case HeavyWhipTrainer:
                    heavy ??= WildernessSpirits.Load("WhipHammer",4096,2112);
                    break;
                case MercilessLash:
                    lash ??= WildernessSpirits.Load("WhipCircle",4096,2112);
                    break;
                case VolleyTrainer:
                    shaft ??= WildernessSpirits.Load("VolleyShaft",576,86);
                    spark ??= WildernessSpirits.Load("ArrowSpark",1104,920);
                    break;
                case GuardMaster:
                    wolf ??= WildernessSpirits.Load("WatchWolf",2304,2304);
                    ward ??= WildernessSpirits.Load("WatchWard",2560,2560);
                    break;
                default: return false;
            }
            return true;
        }
        catch (Exception e) { GD.PushWarning("[Arsenal] " + e.Message); return false; }
    }

    // Progress 0.25 is the hit. No delay is added to the combat command.
    internal static AttackCommand WithArsenal(this AttackCommand command, Creature target)
    {
        if (command.ModelSource is not TrainerCard card ||
            card is not (HeavyWhipTrainer or MercilessLash or VolleyTrainer)) return command;
        bool hit = false;
        Node2D? layer = null;
        void Start(Creature victim)
        {
            try
            {
                if (layer != null || !Warm(card) || NCombatRoom.Instance is not { } room ||
                    room.GetCreatureNode(victim) is not { } view || !view.IsInsideTree()) return;
                bool fast = PrideCue.Fast;
                float phase = 0;
                layer = new Node2D { TextureFilter = CanvasItem.TextureFilterEnum.Linear };
                room.CombatVfxContainer.AddChild(layer);
                layer.GlobalPosition = view.VfxSpawnPosition;
                var canvas = layer;
                if (card is VolleyTrainer)
                {
                    // Sample the same combat counter as CalculatedDamage. Never consume combat RNG.
                    int n = Math.Clamp(InstinctEngine.TriggerCount(card.Owner), 0, 50);
                    int count = 6 + n + Math.Min(16, n);
                    canvas.Draw += () => Rain(canvas, count, phase);
                }
                else
                {
                    var sheet = card is MercilessLash ? lash! : heavy!;
                    canvas.Draw += () => DrawFrame(canvas, sheet, 8, 512, 352,
                        phase < .25f ? 48*phase : 12 + 35*(phase-.25f)/.75f,
                        new Rect2(-353,-185,512,352), 1);
                }
                float lead = fast ? .075f : .15f;
                float tail = fast ? .425f : .63f;
                float contact = hit ? 0 : -1;
                var tween = canvas.CreateTween();
                tween.TweenMethod(Callable.From<float>(elapsed =>
                {
                    if (contact < 0 && (hit || elapsed >= lead+.1f)) contact = elapsed;
                    phase = contact < 0 ? Math.Min(.244f, .25f*elapsed/lead)
                        : Math.Min(1, .25f + .75f*(elapsed-contact)/tail);
                    canvas.QueueRedraw();
                }),0f,lead+tail+.15f,lead+tail+.15f);
                tween.TweenCallback(Callable.From(canvas.QueueFree));
            }
            catch (Exception e) { layer?.QueueFree(); GD.PushWarning("[Arsenal] " + e.Message); }
        }
        command.WithAttackerFx(() => { Start(target); return null; });
        return command.WithHitVfxNode(actual => { hit = true; Start(actual); return null; });
    }

    // Straight-alpha cells. Draw the incoming frame over the outgoing one.
    static void DrawFrame(Node2D node, Texture2D sheet, int cols, int w, int h,
        float frame, Rect2 bounds, float alpha)
    {
        int i = (int)frame;
        float mix = frame-i;
        node.DrawTextureRectRegion(sheet, bounds, new Rect2(i%cols*w,i/cols*h,w,h),
            new Color(1,1,1,alpha*(1-mix*mix)));
        if (mix <= .001f || ++i >= cols*(sheet.GetHeight()/h)) return;
        node.DrawTextureRectRegion(sheet, bounds, new Rect2(i%cols*w,i/cols*h,w,h),
            new Color(1,1,1,alpha*mix*(2-mix)));
    }

    static float Ease(float t)
    {
        t = Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    static void Rain(Node2D node, int count, float phase)
    {
        for (int i = count-1; i >= 0; i--)
        {
            float depth = (i*37%101)/100f;
            float delay = i == 0 ? 0 : .023f + .421f*(i-1)/(count-1);
            float age = phase-.25f-delay;
            float remaining = Math.Max(0,-age/(.25f+.042f*depth));
            if (remaining >= 1 || age >= .305f) continue;
            var end = i == 0 ? Vector2.Zero : new Vector2(i*73%211-105,i*43%109-35);
            if (age < .065f)
            {
                var travel = new Vector2(292+i*29%65,686);
                float strength = 1-Ease(age/.065f);
                float length = (i == 0 ? 314 : 171+101*depth)*strength;
                float opacity = Ease((1-remaining)/.21f)*strength*(i == 0 ? 1 : .71f+.29f*depth);
                node.DrawSetTransform(end-travel*remaining,travel.Angle(),Vector2.One);
                node.DrawTextureRect(shaft!,new Rect2(-.99f*length,-.07465f*length,length,.1493f*length),
                    false,new Color(1,1,1,opacity));
                node.DrawSetTransform(Vector2.Zero,0,Vector2.One);
            }
            if (age < 0) continue;
            float size = i == 0 ? 196 : 76+43*depth;
            DrawFrame(node,spark!,6,184,184,1+28*age/.305f,
                new Rect2(end-Vector2.One*(size*.5f),Vector2.One*size),i == 0 ? 1 : .72f);
        }
    }

    // The back layer condenses into the ward before the front layer disperses.
    // Interpolate additive samples to keep both timelines smooth at any frame rate.
    static Node2D GuardLayer(Texture2D sheet, int columns, Rect2 bounds, float gain, Func<float> progress)
    {
        var layer = new Node2D
        {
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        int size = sheet.GetWidth()/columns;
        layer.Draw += () =>
        {
            float frame = progress() * (columns*columns-1);
            int index = (int)frame;
            void Sample(int i, float weight)
            {
                if (weight <= 0 || i >= columns*columns) return;
                var source = new Rect2(i%columns*size,i/columns*size,size,size);
                float brightness = gain*weight;
                layer.DrawTextureRectRegion(sheet,bounds,source,new Color(brightness,brightness,brightness,1));
            }
            float fraction = frame-index;
            Sample(index,1-fraction);
            Sample(index+1,fraction);
        };
        return layer;
    }

    internal static void Guard(GuardMaster card)
    {
        Node2D? spirit = null, shield = null;
        try
        {
            if (!Warm(card) || NCombatRoom.Instance is not { } room ||
                room.GetCreatureNode(card.Owner.Creature) is not { } hero || !hero.IsInsideTree()) return;
            var feet = hero.GetBottomOfHitbox();
            float phase = 0;
            spirit = GuardLayer(wolf!,6,new Rect2(-285,-537,570,570),1,() => Math.Min(phase/.735f,1));
            hero.AddChild(spirit);
            hero.MoveChild(spirit,hero.Visuals.GetIndex());
            spirit.GlobalPosition = feet;
            shield = GuardLayer(ward!,8,new Rect2(-279,-439,558,558),.83f,() => phase);
            room.CombatVfxContainer.AddChild(shield);
            shield.GlobalPosition = feet;
            shield.TreeExiting += () => { if (GodotObject.IsInstanceValid(spirit)) spirit.QueueFree(); };
            var tween = shield.CreateTween();
            tween.TweenMethod(Callable.From<float>(v =>
            {
                phase = v;
                shield.QueueRedraw();
                if (GodotObject.IsInstanceValid(spirit)) spirit.QueueRedraw();
            }),0f,1f,PrideCue.Fast ? .73f : 1.14f);
            tween.TweenCallback(Callable.From(shield.QueueFree));
        }
        catch (Exception e) { spirit?.QueueFree(); shield?.QueueFree(); GD.PushWarning("[Guard] " + e.Message); }
    }
}
