#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace MedievalSpire.CardEffects;

internal static partial class CombatFlourish
{
    // Gameplay waits depend only on the card. Missing visuals or a remote hand never change them.
    static async Task Timed(Motif kind, Func<float,Action?> start)
    {
        var (fast,normal)=FlourishArt.Timing(kind,false);
        Action? land=null;
        try { if (Bootstrap.Enabled) land=start(Quick ? fast : normal); }
        catch(Exception e) { GD.PushWarning("[CardEffects] " + e.Message); }
        await Cmd.CustomScaledWait(fast,normal);
        land?.Invoke();
    }

    internal static Task Cast(Motif kind,Creature caster,Creature enemy,int count=1)
        => Timed(kind,flight =>
        {
            if(!Position(caster,out var p) || !Position(enemy,out var q)) return null;
            if(kind==Motif.Reagent) p+=new Vector2(q.X<p.X?-68:68,-18);
            return Play(kind,p,q,0,count,0,flight);
        });

    // Holder positions are converted into the combat UI canvas, including its scale.
    static Vector2 HandPoint(NHandCardHolder holder,bool destination)
    {
        var card=holder.CardNode!;
        var p=card.GetGlobalTransform()*(card.Size*new Vector2(.5f,.25f));
        if(destination) p+=holder.GetParent<Control>().GetGlobalTransform().BasisXform(holder.TargetPosition-holder.Position);
        p.Y=MathF.Min(p.Y,card.GetViewportRect().Size.Y-58);
        return p;
    }

    internal static Task ReturnNote(Creature caster,Vector2? hit,CardModel chosen,int pitch)
        => Timed(Motif.ReturnNote,flight =>
        {
            var room=NCombatRoom.Instance;
            if(room==null || !Position(caster,out var actor)) return null;
            var start=hit ?? actor;
            if(LocalContext.IsMe(chosen.Owner) && room.Ui.Hand.GetCardHolder(chosen) is NHandCardHolder h)
            {
                start=room.Ui.GetCanvasTransform().AffineInverse()*(room.CombatVfxContainer.GetCanvasTransform()*start);
                return Play(Motif.ReturnNote,start,HandPoint(h,true),0,1,pitch,flight,ui:true);
            }
            return Play(Motif.ReturnNote,start,actor,0,1,pitch,flight);
        });

    internal static Task Shuffle(List<CardModel> cards)
        => Timed(Motif.Shuffle,flight =>
        {
            var room=NCombatRoom.Instance;
            if(room==null || cards.Count==0 || !LocalContext.IsMe(cards[0].Owner)) return null;
            var origins=new List<Vector2>();
            Vector2 center=Vector2.Zero;
            foreach(var card in cards)
            {
                if(room.Ui.Hand.GetCardHolder(card) is not NHandCardHolder h) continue;
                var p=HandPoint(h,false);
                origins.Add(p);
                center+=p;
            }
            if(origins.Count==0) return null;
            center=center/origins.Count+Vector2.Up*204;
            Action? impact=null;
            for(int i=0;i<origins.Count;i++)
                impact+=Play(Motif.Shuffle,origins[i],center,i,origins.Count,0,flight,ui:true);
            return impact;
        });

    // Only subscribe to cards requested by this draw. Failed draws never emit a note.
    static readonly ConditionalWeakTable<CardModel,object> Scores=new();
    internal static void WatchScore(List<CardModel> cards,bool watch)
    {
        foreach(var card in cards)
        {
            if(watch) Scores.AddOrUpdate(card,new object());
            else Scores.Remove(card);
        }
    }

    internal static void InstallScore(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(NCombatUi), nameof(NCombatUi.AddToPlayContainer)),
            postfix:new HarmonyMethod(typeof(CombatFlourish),nameof(ScorePlayed)));
    }

    // Called by the engine's play-pile tween, including melodies granted to other card types.
    static void ScorePlayed(NCard __0)
    {
        try
        {
            if (__0?.Model is not { } card || !Scores.Remove(card) || !Bootstrap.Enabled) return;
            var room=NCombatRoom.Instance;
            if(room==null || !Position(card.Owner.Creature,out var caster)) return;
            var ui=room.Ui;
            var origin=BardCoda.Score.SoundHole(card.Owner.Creature,caster);
            origin=ui.GetCanvasTransform().AffineInverse()*(room.CombatVfxContainer.GetCanvasTransform()*origin);
            var play=ui.PlayContainer;
            var center=play.GetGlobalTransform()*(play.Size*.5f+Vector2.Up*100);
            Play(Motif.Score,origin,center,0,1,0,0,ui:true);
        }
        catch(Exception e) { GD.PushWarning("[Segue] "+e.Message); }
    }
}
