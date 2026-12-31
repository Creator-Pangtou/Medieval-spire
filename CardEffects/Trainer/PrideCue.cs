using System;
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using TrainerMod.Content.Cards;

namespace MedievalSpire.CardEffects.Trainer;

internal static class PrideCue
{
    static ImageTexture? lion, wave, rake, feral, amber;
    internal static bool Fast => SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
    internal static float Ease(float t)
    {
        t = Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    internal static ImageTexture? Warm(object? card)
    {
        try
        {
            if (!Bootstrap.Enabled || NCombatRoom.Instance == null) return null;
            switch (card)
            {
                case RoarTrainer:
                    wave ??= WildernessSpirits.Load("LionWave",1152,1920);
                    return lion ??= WildernessSpirits.Load("RoaringLion",2112,2112);
                case FrenziedClawTrainer: return feral ??= WildernessSpirits.Load("FeralRake",1520,1360);
                case ClawCommand: return rake ??= WildernessSpirits.Load("GoldRake",1520,1360);
                case PrimalWildness: return Shell();
                default: return null;
            }
        }
        catch (Exception e) { GD.PushWarning("[PrideCue] " + e.Message); return null; }
    }

    internal static ImageTexture Shell() => amber ??= WildernessSpirits.Load("AncientAmber",2112,2112);
    internal static Sprite2D Sheet(ImageTexture texture, int n = 6) => new()
    {
        Texture = texture, Hframes = n, Vframes = n,
        TextureFilter = CanvasItem.TextureFilterEnum.Linear
    };

    // A single source for a group roar. Rakes are per resolved hit, including extra hits.
    internal static AttackCommand Attach(this AttackCommand attack)
    {
        if (attack.ModelSource is RoarTrainer)
        {
            bool started = false;
            attack.WithAttackerFx(() =>
            {
                if (!started && attack.Attacker is { } source && Warm(attack.ModelSource) is { } art)
                {
                    started = true;
                    Roar(source,art);
                }
                return null;
            });
        }
        else if (attack.ModelSource is ClawCommand claw)
        {
            int index = 0;
            ulong next = 0;
            attack.WithHitVfxNode(target =>
            {
                Sprite2D? sprite = null;
                try
                {
                    if (Warm(claw) is not { } art || NCombatRoom.Instance is not { } room ||
                        room.GetCreatureNode(target) is not { } node || !node.IsInsideTree()) return null;
                    bool wild = claw is FrenziedClawTrainer, fast = Fast;
                    int i = index++;
                    sprite = Sheet(art,5);
                    room.CombatVfxContainer.AddChild(sprite);
                    sprite.GlobalPosition = node.VfxSpawnPosition + new Vector2(0,15*(i%3-1));
                    sprite.Scale = new Vector2(328f/304,294f/272);
                    sprite.FlipH = i%2 != 0;
                    sprite.Rotation = wild ? 0 : sprite.FlipH ? -.23f : -.14f;
                    // Pets can deliver several hits in one frame. Stagger only their visuals.
                    ulong now = Time.GetTicksMsec();
                    float delay = next > now ? Math.Min((next-now)*.001f,fast ? .34f : .54f) : 0;
                    next = now + (ulong)(delay*1000) + (fast ? 105UL : 166UL);
                    var tween = sprite.CreateTween();
                    if (delay > 0) tween.TweenInterval(delay);
                    tween.TweenMethod(Callable.From<float>(v => sprite.Frame = Mathf.RoundToInt(v)),
                        0f,24f,(wild ? .46f : .39f)*(fast ? .59f : .94f));
                    tween.TweenCallback(Callable.From(sprite.QueueFree));
                }
                catch (Exception e) { sprite?.QueueFree(); GD.PushWarning("[Claw] " + e.Message); }
                return null;
            });
        }
        return attack;
    }

    static void Roar(Creature source, ImageTexture art)
    {
        Sprite2D? head = null, sound = null;
        try
        {
            if (NCombatRoom.Instance is not { } room || room.GetCreatureNode(source) is not { } node ||
                !node.IsInsideTree() || wave == null) return;
            var foot = node.GetBottomOfHitbox();
            float height = Math.Clamp(foot.Y-node.VfxSpawnPosition.Y,65,160);
            float reach = 864;
            if (source.CombatState is { } battle)
                foreach (var enemy in battle.HittableEnemies)
                    if (room.GetCreatureNode(enemy) is { } view)
                        reach = Math.Max(reach,view.VfxSpawnPosition.X-foot.X+115);
            head = Sheet(art);
            node.AddChild(head);
            node.MoveChild(head,node.Visuals.GetIndex());
            sound = Sheet(wave);
            room.CombatVfxContainer.AddChild(sound);
            sound.Scale = new Vector2(294f/192,455f/320);
            sound.TreeExiting += () => { if (GodotObject.IsInstanceValid(head)) head.QueueFree(); };
            bool fast = Fast;
            var tween = sound.CreateTween();
            tween.TweenMethod(Callable.From<float>(t =>
            {
                if (GodotObject.IsInstanceValid(head) && head.IsInsideTree())
                {
                    head.Frame = Mathf.RoundToInt(t*35);
                    head.Scale = Vector2.One*((390+54*Ease(t/.23f))/352);
                    head.GlobalPosition = foot + new Vector2(-57+46*Ease(t/.3f),-116-height-52*Ease(t/.28f));
                }
                float u = (t-.195f)/.748f;
                sound.Visible = u >= 0 && u <= 1;
                if (!sound.Visible) return;
                sound.Frame = Mathf.RoundToInt(u*35);
                sound.GlobalPosition = foot + new Vector2(135+u*reach,-122-height+(height-18)*Ease(u*2));
            }),0f,1f,fast ? .74f : 1.17f);
            tween.TweenCallback(Callable.From(sound.QueueFree));
            TrainerMod.Patches.TrainerSelectAudio.PlayRoar(room.CombatVfxContainer, fast);
        }
        catch (Exception e) { head?.QueueFree(); sound?.QueueFree(); GD.PushWarning("[Roar] " + e.Message); }
    }
}
