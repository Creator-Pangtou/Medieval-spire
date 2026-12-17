using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt
{
    static readonly Color Moss=new("438e55"), Mist=new("9fe782"), Wine=new("742959"),
        Violet=new("a574ee"), Glass=new("c3fafa");
    static readonly Color[] Suits=[new("df584d"),new("f1b343"),new("69cb98"),new("58acf1"),new("a17be2")];

    void Glissando(float u,float t)
    {
        var normal=Cross((target-source).Normalized());
        float f=Pow(u,1.66f);
        float a=1-Ease(t*1.8f);
        Vector2 At(float x)=>source.Lerp(target,x)+normal*(77*Sin(PI*x)*Sin(x*4.7f));
        if(f>.001f && a>0)
        {
            for(int lane=-2;lane<=2;lane++)
            {
                var line=new Vector2[39];
                for(int j=0;j<39;j++)
                {
                    float x=f*(t*t+(1-t*t)*j/38);
                    line[j]=At(x)+normal*(lane*10*Sin(PI*x)+Sin(x*23-u*10)*7*(1-x));
                    if(lane==0 && j%9==7) Note(line[j],a,.8f);
                }
                Glow(line,lane<0?Gold:Ice,lane==0?3:1.4f,a);
            }
            var p=At(f);
            Star(p,Ice,62,a,-.66f);
            Note(p,a,1.34f);
        }
        if(u<1) return;
        Burst(target,Ice,t,151,13);
        var d=V(-.79f);
        Flare(target+d*(122*Ease(t*4)),d,231*(1-t),9*(1-t),Honey,1-t);
    }

    void Melody(float u,float t)
    {
        Color hue=power>0?Gold:power<0?Ice:Plum;
        float f=Ease(u);
        var axis=Cross((target-source).Normalized());
        Vector2 At(float x)=>source.Lerp(target,x)+axis*(Sin(x*PI)*115*(power==0?1:power));
        if(f>.001f && t<.45f)
        {
            for(int j=-1;j<=1;j++)
            {
                var line=new Vector2[23];
                for(int i=0;i<23;i++)
                {
                    float x=f*(.28f+.72f*i/22);
                    line[i]=At(x)+axis*(j*11*Sin(PI*i/22));
                }
                Glow(line,hue,j==0?3:1,1-Ease(t/.45f));
            }
            Star(At(f),hue,41,1-t);
        }
        if(u<1) return;
        var center=target-Vector2.Down*62;
        Halo(target,115,hue,1-t);
        if(power!=0)
        {
            for(int j=0;j<2;j++)
            {
                var p=center-Vector2.Down*(power*(73*Sqrt(t)-j*25));
                Glow([p+new Vector2(-27,22*power),p,p+new Vector2(27,22*power)],hue,4,1-t);
            }
        }
        else for(int j=-1;j<=1;j+=2)
        {
            var d=new Vector2(j*68*(1-t),0);
            Flare(center+d,Vector2.Down,83,26,Plum,1-t);
            Sweep(center,88,78,0,j*PI+4*t,2.65f,9,Violet,1-t);
        }
        Burst(center,hue,t,114,12);
    }

    // Leave the play area clear so the automatically played card remains readable.
    void Staff(float t)
    {
        float head=Ease(t*2.55f);
        float tail=Ease((t-.32f)/.68f);
        float a=1-Ease((t-.55f)/.45f);
        if(head-tail<.001f) return;
        float sign=source.X<=target.X?1:-1;
        var arrive=target+new Vector2(-sign*112,68);
        Vector2 Path(float x,int lane)
        {
            var p=source.Lerp(arrive,x);
            return p+Vector2.Down*(Sin(PI*x)*(-63+63*Sin(PI*2*x-7*t))+lane*9*Sat(x*6));
        }
        for(int lane=-2;lane<=2;lane++)
        {
            var line=new Vector2[33];
            for(int i=0;i<=32;i++) line[i]=Path(tail+(head-tail)*i/32f,lane);
            ink.DrawPolyline(line,Alpha(lane==0?White:Gold,a*.85f),1.8f,true);
            if(lane==0) Glow(line,Gold,2,a*.7f);
        }
        for(int i=0;i<4;i++)
        {
            float x=(t*1.75f+i*.25f)%1;
            if(x>tail && x<head) Note(Path(x,i%3-1),a,.84f);
        }
        Star(Path(head,0),Gold,41,a);
        float sweep=Ease((t-.28f)/.55f);
        if(sweep<=0) return;
        for(int side=-1;side<=1;side+=2)
        {
            float angle=side<0?PI:0;
            Sweep(target,154,183,-.13f,angle+sweep*2.45f-1.92f,1.92f,7,Gold,a);
            Sweep(target,162,192,-.13f,angle+sweep*2.45f-1.68f,1.6f,3,White,a*.85f);
            var d=V(angle+sweep*2.45f);
            var p=target+new Vector2(d.X*154,d.Y*183).Rotated(-.13f);
            Note(p,a,1.06f);
            Star(p,Gold,32,a);
        }
    }

    void Cards(float u,float t)
    {
        float fan=(beat-(total-1)*.5f)/Max(2,(total-1)*.5f);
        float lift=Ease(u*1.6f);
        float shuffle=Ease((u-.48f)/.52f);
        float back=Ease(t*1.43f);
        float angle=fan*(.8f*shuffle+.15f)+.18f*Sin(PI*u);
        var pivot=target+new Vector2(158*fan,77*fan*fan)*shuffle;
        var p=source.Lerp(pivot,lift).Lerp(source,back);
        p.Y-=Sin(PI*lift)*45+Sin(PI*back)*66;
        p.X+=Sin(PI*lift)*Sin(beat*2.4f+lift*4)*56;
        float a=Ease(6*u)*(1-Ease((t-.48f)/.49f));
        if(a<=0) return;
        var d=V(angle*(1-back));
        var n=Cross(d);
        var color=Suits[beat%Suits.Length];
        float flip=Cos(PI*(Ease((u-.66f)/.34f)*.5f+Ease(t*3)*.5f));
        float w=47*Max(.024f,Abs(flip));
        float h=70;
        Color border=flip>=0?Honey:color;
        Halo(p,106,border,a*.52f);
        Quad(p-d*w-n*h,p+d*w-n*h,p+d*w+n*h,p-d*w+n*h,Obsidian,a);
        for(int j=0;j<2;j++)
        {
            var x=d*w*(1-j*.12f);
            var y=n*h*(1-j*.08f);
            ink.DrawPolyline([p-x-y,p+x-y,p+x+y,p-x+y,p-x-y],Alpha(border,a),j==0?3:1,true);
        }
        Quad(p-n*44,p+d*w*.58f,p+n*44,p-d*w*.58f,border,a);
        Quad(p-n*34,p+d*w*.41f,p+n*34,p-d*w*.41f,flip>=0?Indigo:color,a);
        Star(p,border,22,a,angle);
        if(t>0) Burst(p-n*49,color,t,98,8);
    }

    void Miasma(float u,float t)
    {
        var n=Cross((target-source).Normalized());
        float f=Pow(u,1.65f);
        int count=System.Math.Clamp(total,1,6);
        float a=1-Ease(t*1.8f);
        for(int i=0;i<count;i++)
        {
            float phase=i*PI*2/count+.31f*Sin(8*i);
            var line=new Vector2[29];
            for(int j=0;j<29;j++)
            {
                float s=j/28f;
                float x=f*(s+(1-s)*Ease(t*2));
                float r=(1-x)*(75+33*Sin(PI*x));
                var swirl=V(phase+u*4+x*(4+Sin(i*3.7f)));
                float drift=Sin(PI*x)*(19*Sin(12*x+phase-7*u)+44*Sin(x*4+u*3));
                var p=source.Lerp(target,x)+n*(r*swirl.Y+drift)+Vector2.Right*(r*.45f*swirl.X);
                line[j]=p;
                if(j>0 && f>.01f && a>0)
                {
                    float width=(7+11*s+4*Sin(j*.82f+phase))*a;
                    var prev=line[j-1];
                    Line(prev,p,Obsidian,width*2.2f,.32f*a);
                    Line(prev,p,Moss,width*1.25f,.51f*a);
                    var q=p+n*(width*Sin(phase+s*15-u*9));
                    Flare(q,(p-prev).Normalized(),Min(67,f*125)*s,width*.25f,Venom,a*.6f);
                }
            }
            if(f>.001f && a>0)
            {
                ink.DrawPolyline(line,Alpha(i%2==0?Mist:Venom,.78f*a),2.5f,true);
            }
            Halo(line[28],49,Mist,a);
            Star(line[28],Mist,15,a,phase);
        }
        if(u<1) return;
        Burst(target,Mist,t,169,16);
        for(int i=0;i<4;i++)
        {
            float r=129*(1-Ease(t));
            Sweep(target,r,r*.55f,i*.79f,i+6*t,3.85f,10,Moss,1-t);
        }
    }

    void Flask(float u,float t)
    {
        var colors=new[]{Wine,Violet,Aqua};
        Vector2 At(float x)=>source.Lerp(target,x)-Vector2.Down*(141*Sin(x*PI));
        if(u<1)
        {
            var p=At(u);
            var d=V(7.4f*u-1.18f);
            var n=Cross(d);
            Vector2 P(float x,float y)=>p+d*x+n*y;
            for(int i=0;i<3;i++)
            {
                var path=new Vector2[18];
                for(int j=0;j<18;j++)
                {
                    float x=j/17f;
                    path[j]=At(u*(.51f+x*.49f))+Vector2.Down*((i-1)*18*Sin(PI*x+u*5)*(1-x));
                }
                if(u>.001f) Glow(path,colors[i],3,u);
            }
            Halo(p,76,Violet,.68f);
            Vector2[] bottle=[P(22,-11),P(53,-11),P(53,11),P(22,11),P(-8,36),P(-29,30),P(-39,0),P(-29,-30),P(-8,-36)];
            ink.DrawColoredPolygon(bottle,Alpha(Indigo,.97f));
            ink.DrawColoredPolygon([P(-7,-30),P(-7,30),P(-27,24),P(-35,0),P(-27,-24)],Violet);
            Quad(P(-27,-24),P(-27,24),P(-35,0),P(-32,-6),Wine,.76f);
            Quad(P(-7,-30),P(-7,30),P(-18,26),P(-12,-26),Venom,1);
            ink.DrawPolyline([..bottle,bottle[0]],Obsidian,6,true);
            ink.DrawPolyline([..bottle,bottle[0]],Glass,2.6f,true);
            Line(P(8,-17),P(21,-7),Glass,3,.87f);
            Line(P(21,-7),P(41,-7),Glass,2,.85f);
            Line(P(-24,-23),P(-10,-28),White,4,1);
            Quad(P(48,-14),P(64,-16),P(64,16),P(48,14),Bronze,1);
            Line(P(44,-15),P(44,15),Honey,5,1);
            return;
        }
        for(int i=0;i<3;i++)
        {
            float theta=i*PI*2/3-.9f;
            var hue=colors[i];
            var p=target+V(theta+1.2f*t)*(95*Sqrt(t));
            for(int j=0;j<9;j++)
            {
                var q=p+V(2.4f*j+t*3)*(t*(46+33*Sin(j*7)));
                ink.DrawCircle(q,14+37*Sqrt(t),Alpha(hue,.29f*(1-t)));
            }
            Sweep(target,146*Sqrt(t),116*Sqrt(t),theta,theta+t*3,1.91f,12,hue,1-t);
            Star(p,hue,54,1-t,theta);
        }
        for(int i=0;i<12;i++)
        {
            var d=V(i*2.4f);
            var p=target+d*((105+54*Cos(i*5))*Sqrt(t))+Vector2.Down*(157*t*t);
            Flare(p,V(i+6*t),29*(1-t),6*(1-t),Glass,1-t);
        }
        Burst(target,Glass,t,211,28);
    }
}
