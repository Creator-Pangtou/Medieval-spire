#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.PaladinCode.Animation;
using StS2Mod.StS2ModCode.Animation;

namespace MedievalSpire.CardEffects;

internal static partial class CombatFlourish
{
    static Vector2 UiPoint(NCombatRoom room,Vector2 p) =>
        room.Ui.GetCanvasTransform().AffineInverse()*(room.CombatVfxContainer.GetCanvasTransform()*p);
    static Vector2 Mid(Control c)=>c.GetGlobalTransform()*(c.Size*.5f);

    internal static void PulseHeart(Creature actor,bool plague)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if(!Position(actor,out var p))return;
            var hand=p+new Vector2(84,-30);
            var heart=hand+new Vector2(36,-72);
            Play(plague?Motif.HeartRot:Motif.HeartGift,heart,p,0,1,0,0);
        }
        catch(Exception e){GD.PushWarning("[TerminalIllness] "+e.Message);}
    }

    internal sealed class AscendingScore(Creature owner)
    {
        int steps;
        Vector2 start;
        public void Step()
        {
            try
            {
                if(steps==0)
                {
                    if(!Position(owner,out var p))return;
                    start=BardCoda.Score.SoundHole(owner,p);
                }
                Play(Motif.Ascend,start,start,steps++,1,0,0);
            }
            catch(Exception e){GD.PushWarning("[Climax] "+e.Message);}
        }
        internal void Finish()
        {
            try
            {
                if(steps>0 && NCombatRoom.Instance!=null)
                    Play(Motif.Zenith,start,start,steps-1,steps,0,0);
            }
            catch(Exception e){GD.PushWarning("[Climax] "+e.Message);}
        }
    }

    internal static void SpendCoin(CardModel card,int index)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var room=NCombatRoom.Instance;
            var owner=card.Owner.Creature;
            if(room==null || !Position(owner,out var p))return;
            var start=p+new Vector2(48,105);
            var end=p+new Vector2(70+index%5*34,30);
            bool ui=LocalContext.IsMe(card.Owner);
            NHandCardHolder? hand=null;
            if(ui)
            {
                start=UiPoint(room,start);
                if(card.Pile?.Type==PileType.Hand && room.Ui.Hand.GetCardHolder(card) is NHandCardHolder h)
                {
                    hand=h;
                    end=HandPoint(h,true);
                }
                else if(card.Pile?.Type==PileType.Discard)end=Mid(room.Ui.DiscardPile);
                else if(card.Pile?.Type==PileType.Draw)end=Mid(room.Ui.DrawPile);
                else end=UiPoint(room,end);
            }
            float hue=card.Pool.DeckEntryCardColor.H;
            Play(Motif.Spend,start,end,index,1,hue,0,art=>
            {
                if(hand!=null)art.LiveEnd=()=>GodotObject.IsInstanceValid(hand) &&
                    hand.IsInsideTree() && GodotObject.IsInstanceValid(hand.CardNode) ? HandPoint(hand,true):end;
            },ui);
        }
        catch(Exception e){GD.PushWarning("[Splurge] "+e.Message);}
    }

    internal static AttackCommand BorrowLight(this AttackCommand attack,CardModel? drawn)
    {
        var (fast,normal)=FlourishArt.Timing(Motif.Borrow,false);
        Action? land=null;
        return attack.WithProjectileEffect((cmd,targets)=>
        {
            land=null;
            if(cmd.Attacker is not { } actor || targets.Count==0 ||
                !Position(actor,out var p) || !Position(targets[0],out var goal))return;
            var room=NCombatRoom.Instance!;
            var unit=room.GetCreatureNode(actor);
            var hammer=p+new Vector2(82,-69);
            if(unit?.Visuals?.GetNodeOrNull("%Visuals") is Sprite2D sprite)
                foreach(var node in unit.Visuals.GetChildren())
                    if(node is PaladinSequenceAnimator animator && animator.HammerPosition() is Vector2 bone)
                        hammer=sprite.ToGlobal(bone);
            var from=drawn==null?hammer:p+new Vector2(-60,72);
            bool ui=false;
            if(drawn!=null && LocalContext.IsMe(drawn.Owner) && room.Ui.Hand.GetCardHolder(drawn) is NHandCardHolder holder)
            {
                from=HandPoint(holder,true);
                goal=UiPoint(room,goal);
                hammer=UiPoint(room,hammer);
                ui=true;
            }
            land=Play(Motif.Borrow,from,goal,0,1,ui?1:0,Quick?fast:normal,art=>art.Pivot=hammer,ui);
        },_=>land?.Invoke(),fast,normal);
    }

    static Vector2 Twin(Vector2 p)=>p+new Vector2(161,-36);

    internal static Task MirrorCast(Creature owner,IEnumerable<Creature> enemies)
        =>Timed(Motif.Mirror,flight=>
        {
            if(!Position(owner,out var p))return null;
            var twin=Twin(p);
            Action? impact=Play(Motif.Mirror,p,twin,0,1,0,flight);
            foreach(var enemy in enemies)
                if(Position(enemy,out var end))
                    impact+=Play(Motif.Prism,twin+new Vector2(58,-76),end,0,1,0,flight);
            Ghost(owner,p,twin,flight);
            return impact;
        });

    static void Ghost(Creature actor,Vector2 p,Vector2 twin,float flight)
    {
        var room=NCombatRoom.Instance!;
        var unit=room.GetCreatureNode(actor);
        var texture=CharacterReference.Load("Scholar");
        var scale=unit?.Visuals?.GetNodeOrNull("%Visuals") is Sprite2D sprite
            ? sprite.GlobalScale.Abs():Vector2.One*(275f/texture.GetHeight());
        var image=new Sprite2D{Texture=texture,Scale=scale,Modulate=Colors.Transparent};
        room.CombatVfxContainer.AddChild(image);
        var motion=new CharacterPlayback("Scholar");
        motion.Start(image,"attack",texture);
        float tail=Quick?.215f:.32f;
        var tween=image.CreateTween();
        tween.TweenMethod(Callable.From<float>(time=>
        {
            float u=Math.Clamp(time/flight,0,1), t=Math.Clamp((time-flight)/tail,0,1);
            image.GlobalPosition=p.Lerp(twin,u*(2-u))+Vector2.Up*(18*MathF.Sin(MathF.PI*u));
            image.GlobalScale=scale*new Vector2(1-.88f*t*t,1-.61f*t*t);
            image.Modulate=new Color(.66f,.52f,1f,Math.Min(1,u*3)*.68f*(1-t*t));
            motion.Seek(image,.49f*u+.14f*t);
        }),0f,flight+tail,flight+tail);
        tween.TweenCallback(Callable.From(image.QueueFree));
    }

    internal static void MirrorCopy(Creature actor)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var room=NCombatRoom.Instance;
            if(room==null || actor.Player is not { } owner || !LocalContext.IsMe(owner) ||
                !Position(actor,out var p))return;
            Play(Motif.Fold,UiPoint(room,Twin(p)),Mid(room.Ui.DrawPile),0,1,0,0,ui:true);
        }
        catch(Exception e){GD.PushWarning("[PhantomDouble] "+e.Message);}
    }
}
