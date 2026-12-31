using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Cards;

namespace MedievalSpire.CardEffects.Trainer;

internal static class TrapCue
{
    static ImageTexture? snare, death, ice, sand, boulder, blast, chain;

    internal static ImageTexture? Warm(TriggerCard card)
    {
        try
        {
            if (!Bootstrap.Enabled || NCombatRoom.Instance == null) return null;
            return card switch
            {
                SnareTrap => snare ??= WildernessSpirits.Load("TrapSnare",2016,1440),
                DeathTrap => death ??= WildernessSpirits.Load("TrapDeath",2016,1440),
                IceTrap => ice ??= WildernessSpirits.Load("TrapIce",2016,1440),
                QuicksandTrainer => sand ??= WildernessSpirits.Load("TrapSand",2304,1440),
                BoulderTrapTrainer => boulder ??= WildernessSpirits.Load("TrapBoulder",2304,1440),
                BlastTrap => blast ??= WildernessSpirits.Load("TrapBlast",2304,1440),
                ChainTrap => chain ??= WildernessSpirits.Load("TrapChain",2304,1440),
                _ => null
            };
        }
        catch (Exception ex) { GD.PushWarning("[TrapCue] " + ex.Message); return null; }
    }

    // AttackCommand supplies its final random or per-enemy target before damage.
    internal static Func<Creature, Node2D?> OnHit(TriggerCard card) => enemy =>
    {
        Spring(card, enemy);
        return null;
    };

    // Ground anchor survives the enemy being removed during the effect.
    internal static void Spring(TriggerCard card, Creature enemy)
    {
        Sprite2D? sprite = null;
        try
        {
            if (Warm(card) is not { } art || NCombatRoom.Instance is not { } room ||
                room.GetCreatureNode(enemy) is not { } target || !target.IsInsideTree()) return;
            var anchor = target.GetBottomOfHitbox();
            bool fast = PrideCue.Fast;
            float duration = card switch
            {
                QuicksandTrainer => fast ? .66f : 1.04f,
                BoulderTrapTrainer => fast ? .50f : .79f,
                BlastTrap => fast ? .51f : .81f,
                ChainTrap => fast ? .52f : .83f,
                _ => fast ? .63f : 1.02f
            };
            sprite = new Sprite2D
            {
                Texture = art, Hframes = 6, Vframes = 6,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                Scale = Vector2.One * (4f/3f), Offset = new Vector2(0,-76)
            };
            room.CombatVfxContainer.AddChild(sprite);
            sprite.GlobalPosition = anchor;
            var tween = sprite.CreateTween();
            tween.TweenMethod(Callable.From<float>(v => sprite.Frame = Mathf.RoundToInt(v)),0f,35f,duration);
            tween.TweenCallback(Callable.From(sprite.QueueFree));
            if (card is BoulderTrapTrainer)
                TrainerMod.Patches.TrainerSelectAudio.PlayBoulder(room.CombatVfxContainer, fast);
        }
        catch (Exception ex) { sprite?.QueueFree(); GD.PushWarning("[TrapCue] " + ex.Message); }
    }
}
