#nullable enable
using System;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace MedievalSpire.CardEffects;

internal static partial class CombatFlourish
{
    sealed class BloodState
    {
        internal ulong Last;
        internal int Slot;
    }
    static readonly ConditionalWeakTable<Creature,BloodState> Blood = new();

    internal static void Clot(Creature owner,decimal gained)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (!Position(owner,out var p)) return;
            var state=Blood.GetValue(owner,_=>new BloodState());
            var now=Time.GetTicksMsec();
            bool recent=state.Last!=0 && now-state.Last<(Quick?510UL:750UL);
            int n=(int)Math.Clamp(gained,1,recent?2:8);
            if(!recent)state.Slot=0;
            Play(Motif.Clot,p,p,state.Slot,8,n,0);
            state.Slot=(state.Slot+n)%8;
            state.Last=now;
        }
        catch(Exception e){GD.PushWarning("[BloodArmor] "+e.Message);}
    }

    internal static void Drowse(Creature enemy)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var node=NCombatRoom.Instance?.GetCreatureNode(enemy);
            if(!GodotObject.IsInstanceValid(node))return;
            var head=node!.GetTopOfHitbox();
            Play(Motif.Drowse,head,head,0,1,0,0);
        }
        catch(Exception e){GD.PushWarning("[Lullaby] "+e.Message);}
    }

    // Space out simultaneous flashes without introducing waits into block resolution.
    internal sealed class BarrierLayers
    {
        int count;
        ulong first;
        Vector2 anchor;
        internal void Light(Creature owner)
        {
            try
            {
                var now=Time.GetTicksMsec();
                if(count==0)
                {
                    if(!Position(owner,out anchor))return;
                    first=now;
                }
                float lag=Math.Max(0,count*.117f-(now-first)*.001f*(Quick?1.42f:1));
                Play(Motif.Ward,anchor,anchor,count++,3,lag,0);
            }
            catch(Exception e){GD.PushWarning("[ManaBarrier] "+e.Message);}
        }
    }

    internal static Action? ShadowFromDiscard(CardModel card)
    {
        if (!Bootstrap.Enabled) return null;
        try
        {
            var room=NCombatRoom.Instance;
            if(room==null || !LocalContext.IsMe(card.Owner))return null;
            var pile=room.Ui.DiscardPile;
            if(!GodotObject.IsInstanceValid(pile))return null;
            var start=pile.GetGlobalTransform()*(pile.Size*.5f);
            Play(Motif.Rift,start,start,0,1,0,0,ui:true);
            bool arrived=false, finished=false;
            float began=-1;
            var layer=new Node2D{ZIndex=3499,Name="SlyStepTrail"};
            room.Ui.AddChild(layer);
            layer.GlobalPosition=Vector2.Zero;
            FlourishArt? trail=null;
            float progress=0;
            layer.Draw+=()=>trail?.Draw(1,progress*.32f);
            var tween=layer.CreateTween();
            tween.TweenMethod(Callable.From<float>(seconds=>
            {
                if(finished)return;
                try
                {
                    if(card.Pile?.Type!=PileType.Hand ||
                        room.Ui.Hand.GetCardHolder(card) is not NHandCardHolder holder ||
                        holder.CardNode is not { } node || !GodotObject.IsInstanceValid(node))
                    {
                        if(arrived && card.Pile?.Type!=PileType.Hand){finished=true;layer.QueueFree();}
                        return;
                    }
                    if(began<0)began=seconds;
                    progress=Math.Min(1,(seconds-began)*(Quick?1.42f:1)/.32f);
                    var p=node.GetGlobalTransform()*(node.Size*.5f);
                    trail=new FlourishArt(layer,Motif.Shadow,start,p,0,1,0);
                    layer.QueueRedraw();
                    if(!arrived || progress<1)return;
                    if(holder.Position.DistanceTo(holder.TargetPosition)>12 && seconds-began<.65f)return;
                    if(!card.EnergyCost.CostsX && card.EnergyCost.Canonical>=0)
                    {
                        var icon=node.GetNodeOrNull<Control>("%EnergyIcon");
                        var cost=icon!=null ? icon.GetGlobalTransform()*(icon.Size*.5f)
                            : node.GetGlobalTransform()*(node.Size*new Vector2(.13f,.11f));
                        Play(Motif.Glint,cost,cost,0,1,0,0,ui:true);
                    }
                    finished=true;
                    layer.QueueFree();
                }
                catch(Exception e){finished=true;layer.QueueFree();GD.PushWarning("[SlyStep] "+e.Message);}
            }),0f,1.8f,1.8);
            tween.TweenCallback(Callable.From(layer.QueueFree));
            return ()=>arrived=true;
        }
        catch(Exception e){GD.PushWarning("[SlyStep] "+e.Message);return null;}
    }
}
