#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace MedievalSpire.CardEffects;

internal static partial class CombatFlourish
{
    // Bounty is a deferred reward. Match PlayerCmd.GainGold without crediting gold here.
    internal static void Bounty(Creature victim, Creature killer, decimal amount)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (amount <= 0) return;
            if (killer.Player is { } player && LocalContext.IsMe(player))
            {
                SfxCmd.Play(amount >= 100m ? PlayerCmd.goldLargeSfx
                    : amount > 30m ? PlayerCmd.goldMediumSfx : PlayerCmd.goldSmallSfx);
            }
            if (Position(victim,out var from) && Position(killer,out var to))
                Play(Motif.Bounty,from,to,0,1,0,0);
        }
        catch (Exception e) { GD.PushWarning("[WantedPoster] "+e.Message); }
    }

    internal static void Payout(Vector2? from, Creature owner, decimal gold)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (gold>0 && from is Vector2 p && Position(owner,out var to))
                Play(Motif.Coins,p,to,0,1,(float)gold,0);
        }
        catch (Exception e) { GD.PushWarning("[Midas] "+e.Message); }
    }

    static void GildBody(Creature target, float flight)
    {
        var body=NCombatRoom.Instance?.GetCreatureNode(target)?.Visuals;
        if (body==null) return;
        var original=body.Modulate;
        var gold=new Color(1.72f,1.15f,.31f,original.A);
        var tween=body.CreateTween();
        tween.TweenInterval(flight*.68f);
        tween.TweenProperty(body,"modulate",gold,flight*.32f);
        tween.TweenProperty(body,"modulate",original,flight*.9f);
    }

    // A single cast for all eligible enemies. Death prevention and kill ordering stay with the card.
    internal static async Task<Action?> TollFor(Creature[] victims)
    {
        var fades=new List<(Creature victim, NCreature node, Color color, Tween animation)>();
        static async Task RestoreOne(Creature victim, NCreature node, Color color, Tween animation)
        {
            try
            {
                if (GodotObject.IsInstanceValid(animation) && animation.IsValid()) animation.Kill();
                if (GodotObject.IsInstanceValid(node) && !victim.IsAlive && node.DeathAnimationTask is { } death)
                    await death;
            }
            catch(Exception e) { GD.PushWarning("[Elegy] "+e.Message); }
            finally
            {
                if(GodotObject.IsInstanceValid(node) && GodotObject.IsInstanceValid(node.Visuals))
                    node.Visuals.Modulate=color;
            }
        }
        void Restore()
        {
            foreach(var (victim,node,color,animation) in fades)
                _=RestoreOne(victim,node,color,animation);
        }
        try
        {
            await Timed(Motif.Bell,flight=>
            {
                var room=NCombatRoom.Instance;
                if(room==null || SaveManager.Instance.PrefsSave.FastMode==FastModeType.Instant) return null;
                var layer=room.CombatVfxContainer;
                var view=layer.GetViewportRect();
                var inverse=layer.GetCanvasTransform().AffineInverse();
                var top=inverse*view.Position;
                var bottom=inverse*view.End;
                var center=top.Lerp(bottom,.5f);
                var bell=new Vector2(center.X,top.Y+Math.Clamp((bottom.Y-top.Y)*.19f,145,217));
                Action? land=Play(Motif.Bell,top,bell,0,1,bottom.Y-top.Y,flight);
                for(int i=0;i<victims.Length;i++)
                {
                    var node=room.GetCreatureNode(victims[i]);
                    if(node==null || !GodotObject.IsInstanceValid(node.Visuals)) continue;
                    land+=Play(Motif.Soul,node.VfxSpawnPosition,bell,i,victims.Length,0,flight);
                    var body=node.Visuals;
                    var tint=body.Modulate;
                    var tween=body.CreateTween();
                    fades.Add((victims[i],node,tint,tween));
                    tween.TweenInterval(flight*.34f);
                    tween.TweenProperty(body,"modulate",new Color(.45f,.68f,1.2f,0),flight*.66f);
                }
                try
                {
                    var sound=new AudioStreamPlayer { Stream=BardCoda.GreatBell.Chime(), Bus="SFX", PitchScale=.81f, VolumeDb=-4 };
                    layer.AddChild(sound);
                    sound.Finished+=sound.QueueFree;
                    sound.Play();
                }
                catch(Exception e) { GD.PushWarning("[Elegy] "+e.Message); }
                return land;
            });
        }
        catch { Restore(); throw; }
        return Restore;
    }
}
