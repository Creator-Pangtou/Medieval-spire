using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Cards;

namespace MedievalSpire.CardEffects.Trainer;

internal static class CrimsonCue
{
    static ImageTexture? rite, thorn, full, fang, wound, ward;
    static ImageTexture Load(string name) => WildernessSpirits.Load(name,1920,1728);

    internal static void Warm(TrainerCard card)
    {
        try
        {
            if (!Bootstrap.Enabled || NCombatRoom.Instance == null) return;
            switch (card)
            {
                case BloodRite: rite ??= Load("BloodRite"); break;
                case BloodSiphonTrainer:
                    wound ??= Load("SiphonHit");
                    ward ??= Load("SiphonWard");
                    break;
                case StrangleTrainer:
                    thorn ??= Load("Briar");
                    full ??= Load("BriarFull");
                    break;
                case RendTrainer: fang ??= Load("RendFang"); break;
            }
        }
        catch (Exception e) { GD.PushWarning("[Crimson] " + e.Message); }
    }

    static void Play(NCombatRoom room, ImageTexture? art, Vector2 at, float scale, float duration)
    {
        if (art == null) return;
        var sprite = PrideCue.Sheet(art);
        try
        {
            room.CombatVfxContainer.AddChild(sprite);
            sprite.GlobalPosition = at;
            sprite.Scale = Vector2.One * scale;
            var tween = sprite.CreateTween();
            tween.TweenMethod(Callable.From<float>(f => sprite.Frame = Mathf.RoundToInt(f)),0f,35f,duration);
            tween.TweenCallback(Callable.From(sprite.QueueFree));
        }
        catch { sprite.QueueFree(); throw; }
    }

    // Read HP before damage, at the same target selection used by AttackCommand.
    internal static void Hit(TrainerCard card, Creature victim)
    {
        try
        {
            if (!Bootstrap.Enabled || NCombatRoom.Instance is not { } room ||
                room.GetCreatureNode(victim) is not { } view || !view.IsInsideTree()) return;
            Warm(card);
            var at = view.VfxSpawnPosition;
            bool fast = PrideCue.Fast;
            switch (card)
            {
                case BloodRite:
                    Play(room,rite,view.GetBottomOfHitbox()-Vector2.Down*102,1.12f,fast ? .66f : 1.04f);
                    break;
                case StrangleTrainer:
                    Play(room,victim.CurrentHp == victim.MaxHp ? full : thorn,at,1.12f,fast ? .5f : .78f);
                    break;
                case RendTrainer:
                    Play(room,fang,at,1.32f,fast ? .48f : .74f);
                    break;
            }
        }
        catch (Exception e) { GD.PushWarning("[Crimson] " + e.Message); }
    }

    internal static Func<Creature, Node2D?> OnHit(TrainerCard card) => victim =>
    {
        Hit(card,victim);
        return null;
    };

    // Keep the impact point even if the defeated enemy disappears before block is granted.
    internal sealed class Siphon(BloodSiphonTrainer card)
    {
        Vector2? origin;
        internal Node2D? Impact(Creature victim)
        {
            try
            {
                if (Bootstrap.Enabled && NCombatRoom.Instance is { } room &&
                    room.GetCreatureNode(victim) is { } node && node.IsInsideTree())
                {
                    Warm(card);
                    origin = node.VfxSpawnPosition;
                    Play(room,wound,origin.Value,1.16f,.61f*(PrideCue.Fast ? .63f : 1.02f));
                }
            }
            catch (Exception e) { GD.PushWarning("[Siphon] " + e.Message); }
            return null;
        }

        internal void ReturnFlow()
        {
            Node2D? layer = null;
            try
            {
                if (!Bootstrap.Enabled || ward == null || origin is not { } start ||
                    NCombatRoom.Instance is not { } room || room.GetCreatureNode(card.Owner.Creature) is not { } caster ||
                    !caster.IsInsideTree()) return;
                layer = new Node2D();
                room.CombatVfxContainer.AddChild(layer);
                var shield = PrideCue.Sheet(ward);
                layer.AddChild(shield);
                shield.Scale = Vector2.One*1.18f;
                var end = caster.VfxSpawnPosition + new Vector2(start.X > caster.VfxSpawnPosition.X ? 66 : -66,0);
                var from = layer.ToLocal(start);
                var to = layer.ToLocal(end);
                shield.Position = to;
                float phase = 0;
                layer.Draw += () => Streams(layer,from,to,phase);
                var tween = layer.CreateTween();
                tween.TweenMethod(Callable.From<float>(t =>
                {
                    phase = t;
                    shield.Frame = Mathf.RoundToInt(35*Math.Clamp((t-.397f)/.603f,0,1));
                    layer.QueueRedraw();
                }),0f,1f,PrideCue.Fast ? .63f : 1.02f);
                tween.TweenCallback(Callable.From(layer.QueueFree));
            }
            catch (Exception e) { layer?.QueueFree(); GD.PushWarning("[Siphon] " + e.Message); }
        }
    }

    static void Streams(Node2D layer, Vector2 from, Vector2 to, float t)
    {
        for (int lane=-1;lane<=1;lane++)
        {
            float p = (t-.057f*(lane+1))/.52f;
            if (p <= 0 || p > 1.47f) continue;
            Vector2 Point(float u) => from.Lerp(to,u) - Vector2.Down * Mathf.Sin(Mathf.Pi*u)
                * (56+lane*83+13*Mathf.Sin(7*u+lane));
            for (int j=0;j<2;j++)
            {
                var color = j==0 ? new Color("aa063e") : new Color("ff4964");
                for (int i=0;i<39;i++)
                {
                    float u = p-.011f*i;
                    if (u < .01f || u > .99f) continue;
                    float width = (j==0 ? 13 : 4)*Mathf.Pow(1-i/39f,.8f)*PrideCue.Ease(u*10)*PrideCue.Ease((1-u)*12);
                    if (width < .2f) continue;
                    var pos = Point(u);
                    layer.DrawLine(pos,Point(u+.011f),color,width,true);
                    layer.DrawCircle(pos,width*(i is 0 or 10 or 23 ? .75f : .5f),color);
                }
            }
        }
    }
}
