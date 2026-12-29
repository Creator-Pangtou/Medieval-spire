#nullable enable
using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace MedievalSpire.CardEffects;

internal enum Motif { Garrote, Shatter, Page, Rhapsody, Bind, Stitch, Wound, Curse, Die, ToolTrail, Blight, BlightHit, Beat, Shield, Storm, Slide, ReturnNote, Shuffle, Score, Transfer, Reagent, Surgery, Bell, Soul, Wanted, Bounty, Gild, Coins, Drain, Lock, Wheel, Nova, Halo, Well, Clot, Drowse, Rebound, Ward, Rift, Shadow, Glint, HeartGift, HeartRot, Ascend, Zenith, Spend, Borrow, Mirror, Prism, Fold }

internal static partial class CombatFlourish
{
    static bool Quick => SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;

    internal static AttackCommand Flourish(this AttackCommand attack, Motif kind, int count, decimal power = 0)
    {
        int index = 0;
        Action? land = null;
        Vector2? orbit = null;
        FlourishArt? previous = null;
        // Replace the existing pre-hit wait for Page and Shatter. Never roll targets in VFX.
        (float fast, float normal) = kind switch
        {
            Motif.Garrote => (.23f, .36f),
            Motif.Rhapsody => (.135f, .215f),
            Motif.Page => (.115f, .175f),
            Motif.Surgery => FlourishArt.Timing(kind, false),
            _ => (.125f, .19f)
        };
        float windup = kind == Motif.Page ? .30f : kind == Motif.Surgery ? .22f : 0;
        return attack.WithProjectileEffect((cmd, targets) =>
        {
            land = null;
            int beat = index;
            if (cmd.Attacker is not { } caster || targets.Count == 0) return;
            if (!Position(caster, out var start) || !Position(targets[0], out var end)) return;
            start = kind switch
            {
                Motif.Page => orbit ??= start + new Vector2(end.X < start.X ? -171 : 171, -24),
                Motif.Rhapsody => BardCoda.Score.SoundHole(caster, start),
                Motif.Garrote => start + new Vector2(52, 8),
                _ => start
            };
            float flight = (Quick ? fast : normal) + (beat == 0 ? windup * (Quick ? .65f : 1) : 0);
            if (previous != null) previous.HandedOff = true;
            land = Play(kind, start, end, beat, count, (float)power, flight, art => previous = art);
        }, _ => { index++; land?.Invoke(); land = null; }, fast, normal, windup);
    }

    // Capture the game's chosen recipients once per hit. Visuals never draw from combat RNG.
    internal static AttackCommand Volley(this AttackCommand attack, Motif kind, decimal strength = 0,
        bool automatic = false, Action<Vector2>? remember = null)
    {
        (float fast, float normal) = FlourishArt.Timing(kind, automatic);
        Action? hit = null;
        int wave = 0;
        // One fixed position per creature per cast, even when the previous hit caused recoil.
        var wells = kind == Motif.Well
            ? new System.Collections.Generic.Dictionary<Creature, Vector2>()
            : null;
        return attack.WithProjectileEffect((cmd, targets) =>
        {
            hit = null;
            if (cmd.Attacker is not { } caster || !Position(caster, out var start)) return;
            var points = new System.Collections.Generic.List<Vector2>();
            foreach (var enemy in targets)
            {
                if (!Position(enemy, out var p)) continue;
                if (wells == null)
                {
                    points.Add(p);
                    continue;
                }
                if (wells.TryGetValue(enemy,out var anchor)) p=anchor;
                else wells[enemy]=p;
                hit += Play(kind,start,p,points.Count,targets.Count,(float)strength,Quick ? fast : normal,
                    art => art.Wave=wave);
                points.Add(p);
            }
            if (wells != null) return;
            if (points.Count == 0) return;
            float flight = Quick ? fast : normal;
            float sign = points[0].X < start.X ? -1 : 1;
            start += kind switch
            {
                Motif.Gild => new Vector2(73*sign, -49),
                Motif.Slide => BardCoda.Score.SoundHole(caster,start)-start,
                Motif.Die => new Vector2(55*sign, 6),
                Motif.Shield => new Vector2(68*sign, 12),
                Motif.Blight => new Vector2(78*sign, -15),
                _ => Vector2.Zero
            };
            if (kind == Motif.Blight)
            {
                float x = sign > 0 ? points.Max(p => p.X) : points.Min(p => p.X);
                // VfxSpawnPosition is a canvas coordinate. Include camera zoom and viewport stretch.
                var layer = NCombatRoom.Instance!.CombatVfxContainer;
                var view = layer.GetViewportRect();
                var toWorld = layer.GetCanvasTransform().AffineInverse();
                var far = sign > 0 ? view.End.X : view.Position.X;
                float edge1 = (toWorld * new Vector2(far, view.Position.Y)).X;
                float edge2 = (toWorld * new Vector2(far, view.End.Y)).X;
                float limit = MathF.Max(sign*x, MathF.Max(sign*edge1, sign*edge2));
                var end = new Vector2((limit + 180)*sign, start.Y);
                hit = Play(kind, start, end, 0, points.Count, 0, flight);
            }
            for (int i = 0; i < points.Count; i++)
            {
                remember?.Invoke(points[i]);
                if (kind == Motif.Gild && targets.Count == 1) GildBody(targets[0], flight);
                hit += Play(kind == Motif.Blight ? Motif.BlightHit : kind,
                    start, points[i], i, points.Count, (float)strength, flight);
            }
        }, _ => { wave++; hit?.Invoke(); }, fast, normal);
    }

    internal static void TrailToTool(Vector2? from, MegaCrit.Sts2.Core.Models.CardModel? tool)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (from is not Vector2 p || tool?.Pile?.Type != MegaCrit.Sts2.Core.Entities.Cards.PileType.Hand) return;
            var card = MegaCrit.Sts2.Core.Nodes.Cards.NCard.FindOnTable(tool);
            var room = NCombatRoom.Instance;
            if (room == null || !GodotObject.IsInstanceValid(card) || !card!.IsVisibleInTree()) return;
            var q = room.CombatVfxContainer.GetCanvasTransform().AffineInverse()
                * card.GetGlobalTransformWithCanvas().Origin;
            if (q.DistanceTo(p)>50) Play(Motif.ToolTrail,p,q,0,1,0,0);
        }
        catch (Exception e) { GD.PushWarning("[NineSidedDie] " + e.Message); }
    }

    static bool Position(Creature creature, out Vector2 p)
    {
        p = default;
        var node = NCombatRoom.Instance?.GetCreatureNode(creature);
        if (!GodotObject.IsInstanceValid(node)) return false;
        p = node!.VfxSpawnPosition;
        return true;
    }

    internal static void Bind(Creature doll, bool reinforce)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (doll.CombatState is not { } combat || !Position(doll, out var p)) return;
            Play(Motif.Stitch, p, p, 0, 1, reinforce ? 1 : 0, 0);
            foreach (var enemy in combat.GetTeammatesOf(doll).Where(t => t != doll && t.IsAlive))
                if (Position(enemy, out var q)) Play(Motif.Bind, p, q, 0, 1, 0, 0);
        }
        catch (Exception e) { GD.PushWarning("[Doll] " + e.Message); }
    }

    internal static void Transfer(Creature doll, Creature victim, bool curse)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (Position(doll, out var p) && Position(victim, out var q))
                Play(curse ? Motif.Curse : Motif.Wound, p, q, 0, 1, 0, 0);
        }
        catch (Exception e) { GD.PushWarning("[Doll] " + e.Message); }
    }

    static Action Play(Motif kind, Vector2 start, Vector2 end, int index, int count, float power, float flight, Action<FlourishArt>? onStart = null, bool ui = false)
    {
        var layer = NCombatRoom.Instance!.CombatVfxContainer;
        var ink = new Node2D { Name = "Card" + kind };
        if (ui) { ink.ZIndex = 3500; NCombatRoom.Instance!.Ui.AddChild(ink); }
        else layer.AddChild(ink);
        ink.GlobalPosition = Vector2.Zero;
        var art = new FlourishArt(ink, kind, start, end, index, count, power);
        onStart?.Invoke(art);
        float time = 0, impact = flight > 0 ? -1 : 0, rate = Quick ? 1.42f : 1;
        ink.Draw += () =>
        {
            float u = flight > 0 && impact < 0 ? Math.Min(.98f, time / flight) : 1;
            art.Draw(u, impact < 0 ? -1 : (time - impact) * rate);
        };
        var tween = ink.CreateTween();
        tween.TweenMethod(Callable.From<float>(t =>
        {
            time = t;
            if (impact >= 0 && (time - impact) * rate > art.Duration) ink.QueueFree();
            else ink.QueueRedraw();
        }), 0f, 3f, 3);
        tween.TweenCallback(Callable.From(ink.QueueFree));
        return () => { if (impact < 0) impact = time; };
    }
}
