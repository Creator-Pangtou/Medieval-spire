using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace MedievalSpire.CardEffects.Trainer;

internal static class DynamiteCue
{
    const string CrackName = "TimedDynamiteCracks";
    // The first .25/.35 seconds already run during the automatic Play-pile animation.
    const float FastSpread = .61f, NormalSpread = 1f;
    const float FastWait = FastSpread + .09f - .25f;
    const float NormalWait = NormalSpread + .15f - .35f;
    static ImageTexture? cracks, blast;

    static ImageTexture Atlas(string name, int width, int height)
    {
        using var stream = typeof(DynamiteCue).Assembly.GetManifestResourceStream(
            $"MedievalSpire.CardEffects.{name}.png") ?? throw new FileNotFoundException(name);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != width || image.GetHeight() != height)
            throw new InvalidDataException(name);
        return ImageTexture.CreateFromImage(image);
    }

    internal static void Warm()
    {
        if (!Bootstrap.Enabled || NCombatRoom.Instance == null) return;
        try
        {
            cracks ??= Atlas("DynamiteCrack", 1500, 2110);
            blast ??= Atlas("DynamiteBlast", 3456, 2592);
        }
        catch (Exception e) { GD.PushWarning("[Dynamite] " + e.Message); }
    }

    static FastModeType Mode => SaveManager.Instance.PrefsSave.FastMode;
    static Sprite2D Sheet(ImageTexture texture, int columns, int rows) => new()
    {
        Texture = texture, Hframes = columns, Vframes = rows,
        TextureFilter = CanvasItem.TextureFilterEnum.Linear
    };

    // AutoPlay may reparent the card while it is already in Play.
    // Follow the live card every frame, without writing to the pooled NCard.
    static readonly System.Collections.Generic.Dictionary<CardModel, Sprite2D> Armed =
        new(System.Collections.Generic.ReferenceEqualityComparer.Instance);

    static void Release(CardModel card)
    {
        if (!Armed.Remove(card, out var overlay) || !GodotObject.IsInstanceValid(overlay)) return;
        overlay.Hide();
        overlay.QueueFree();
    }

    internal static void Arm(CardModel card)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (Mode == FastModeType.Instant || NCombatRoom.Instance is not { } room) return;
            Warm();
            if (cracks == null) return;
            Release(card);
            var overlay = Sheet(cracks, 5, 5);
            overlay.Name = CrackName;
            overlay.Visible = false;
            overlay.ZIndex = 100;
            room.Ui.AddChild(overlay);
            Armed[card] = overlay;
            overlay.TreeExiting += () =>
            {
                if (Armed.TryGetValue(card, out var current) && current == overlay) Armed.Remove(card);
            };
            float duration = Mode == FastModeType.Fast ? FastSpread : NormalSpread;
            void Track(float elapsed)
            {
                if (overlay.IsQueuedForDeletion()) return;
                try
                {
                    if (card.Pile?.Type != MegaCrit.Sts2.Core.Entities.Cards.PileType.Play || !Bootstrap.Enabled)
                    {
                        Release(card);
                        return;
                    }
                    var view = NCard.FindOnTable(card);
                    overlay.Visible = view != null && view.IsVisibleInTree();
                    if (view == null) return;
                    overlay.GlobalTransform = overlay.GetCanvasTransform().AffineInverse()
                        * view.GetGlobalTransformWithCanvas() * new Transform2D(0, view.Size * .5f);
                    overlay.Frame = Mathf.RoundToInt(Mathf.Min(1,elapsed/duration)*24);
                }
                catch (Exception e) { Release(card); GD.PushWarning("[Dynamite] track " + e.Message); }
            }
            var tween = overlay.CreateTween();
            tween.TweenMethod(Callable.From<float>(Track), 0f, duration+1, duration+1);
            tween.TweenCallback(Callable.From(() => { if (!overlay.IsQueuedForDeletion()) Release(card); }));
        }
        catch (Exception e) { Release(card); GD.PushWarning("[Dynamite] arm " + e.Message); }
    }

    internal static AttackCommand Configure(AttackCommand attack, CardModel card)
    {
        // The trainer's Attack event also plays the whip. Never emit it for this attack.
        return attack.WithNoAttackerAnim().WithWaitBeforeHit(FastWait, NormalWait)
            .BeforeDamage(() =>
            {
                try { Detonate(card); }
                catch (Exception e) { GD.PushWarning("[Dynamite] blast " + e.Message); }
                return Task.CompletedTask;
            });
    }

    static void Detonate(CardModel card)
    {
        if (NCombatRoom.Instance is not { } room) return;
        var view = NCard.FindOnTable(card);
        Release(card);
        if (!Bootstrap.Enabled) return;
        Warm();
        if (blast == null) return;
        var size = room.GetViewportRect().Size;
        var origin = view == null ? size * .5f :
            view.GetGlobalTransformWithCanvas() * (view.Size * .5f + new Vector2(0,-44));
        var layer = new CanvasLayer { Layer = 2, Name = "DynamiteImpact" };
        room.AddChild(layer);
        var sprite = Sheet(blast, 6, 8);
        layer.AddChild(sprite);
        void Paint(float t)
        {
            sprite.Frame = Mathf.RoundToInt(t*47);
            float follow = Mathf.Max(0, 1-t/.23f);
            var offset = (origin - size*.5f) * (follow*follow);
            sprite.Position = size*.5f + offset;
            sprite.Scale = (size + offset.Abs()*2) / new Vector2(576,324);
        }
        Paint(0);
        var tween = layer.CreateTween();
        tween.TweenMethod(Callable.From<float>(Paint), 0f, 1f, Mode == FastModeType.Normal ? .92 : .60);
        tween.TweenCallback(Callable.From(layer.QueueFree));
        // The knight bomb has ~0.4 s of lead-in. The fast flash peaks after just 0.115 s.
        SfxCmd.Play(Mode == FastModeType.Fast
            ? "event:/sfx/enemy/enemy_attacks/living_fog/living_fog_explode"
            : "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_attack_bomb");
    }
}
