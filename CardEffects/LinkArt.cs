#nullable enable
using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt
{
    internal Vector2 Pivot;
    internal System.Func<Vector2>? LiveEnd;
    static readonly Color DeepSea=new("103743"), LilacGlow=new("ceb7ff"),Midnight=new("151027");

    void Heart(float t)
    {
        bool rot=kind==Motif.HeartRot;
        float a=Ease(t*7)*(1-Ease((t-.64f)/.36f));
        float pulse=1.17f+.31f*Sin(PI*Sat((t-.15f)*6))+.15f*Sin(PI*Sat((t-.38f)*7));
        var p=source+Vector2.Up*(10*Sin(PI*t));
        if(!rot && a>.005f)
        {
            Vector2 Pt(float x,float y)=>p+new Vector2(x,y).Rotated(-.24f)*(pulse*Min(1,t*8));
            for(int i=0;i<4;i++)
            {
                float x=i*11-18;
                var tip=Pt(x*1.3f,-52+6*Sin(i));
                var bend=Pt(x*.4f,-30);
                Line(Pt(0,0),bend,Midnight,9,a);
                Line(bend,tip,DeepSea,8,a);
                Line(bend+Vector2.Left*3,tip,Teal,1.7f,a);
                Star(tip,Teal,12,a);
            }
            Vector2[] body=[Pt(-30,-11),Pt(-23,-27),Pt(-9,-34),Pt(0,-26),Pt(17,-30),
                Pt(31,-15),Pt(28,9),Pt(7,42),Pt(-14,25),Pt(-26,10)];
            ink.DrawColoredPolygon(body,Alpha(Midnight,a));
            ink.DrawPolyline([..body,body[0]],Alpha(Teal,a*.86f),2.4f,true);
            Quad(Pt(-26,-11),Pt(-19,-26),Pt(-3,-22),Pt(6,34),DeepSea,a);
            Quad(Pt(-20,-9),Pt(-8,-27),Pt(-5,4),Pt(-12,10),Sea,.55f*a);
            Glow([Pt(14,-26),Pt(1,-4),Pt(5,6),Pt(4,28)],Teal,2.2f,a);
            Line(Pt(2,-3),Pt(-18,7),Teal,1.5f,a);
            var q=Pt(2,-4);
            Star(q,Gold,25*(pulse-.76f),a);
            for(int i=0;i<2;i++)
            {
                float f=Sat((t-.21f-.15f*i)*1.8f);
                if(f<=0)continue;
                Sweep(q,113*f,86*f,-.28f,3*t+i*PI,5.6f,6,Gold,Sin(PI*f));
                var end=p.Lerp(target,Ease(f))+Vector2.Up*45*Sin(PI*f);
                Flare(end,(target-p).Normalized(),57*f,6,Gold,Sin(PI*f));
                Star(end,Gold,31,Sin(PI*f));
            }
        }
        if(!rot)return;
        var hand=target+new Vector2(84,-30);
        for(int j=0;j<3;j++)
        {
            float f=Sat(t*1.65f-j*.16f);
            if(f<.01f)continue;
            var path=new Vector2[22];
            for(int i=0;i<22;i++)
            {
                float x=i/21f*f;
                path[i]=source.Lerp(hand,Sat(x*2.6f)).Lerp(target,Ease((x-.35f)/.65f))
                    +V(12*x+j*2.094f)*(Sin(x*PI)*(13+4*Sin(31*x)));
            }
            ink.DrawPolyline(path,Alpha(Midnight,a),8,true);
            ink.DrawPolyline(path,Alpha(Teal,.91f*a),2.6f,true);
            Star(path[21],Aqua,21,a);
        }
        Sweep(target,69,82,.27f,t*7,5,6,Teal,a);
    }

    void Ascent(float t)
    {
        bool finish=kind==Motif.Zenith;
        float a=1-Ease((t-.59f)/.41f);
        var center=source+new Vector2(155,-79);
        int last=System.Math.Min(beat,8);
        Vector2 Step(int n)=>source+new Vector2(54+n*38,15-n*31);
        if(!finish)
        {
            for(int i=0;i<=last;i++)
            {
                float rise=i==last?Ease(t*5):1;
                if(rise<.01f)continue;
                var p=Step(i)+Vector2.Down*37*(1-rise);
                var x=new Vector2(37,-2)*rise;
                var y=new Vector2(11,-7)*rise;
                Quad(p-x,p+x,p+x+y,p-x+y,Bronze,.7f*a);
                Line(p-x,p+x,Gold,3,a);
                Note(p+Vector2.Up*(11+4*Sin(t*7+i)),a*rise,i==last?1.1f:.76f);
                if(i==last) Star(p,Gold,53*Sin(PI*Sat(t*2.3f)),a);
            }
            return;
        }
        float f=Ease((t-.12f)*3.3f), glow=Sin(PI*Sat((t-.13f)*1.2f));
        if(glow<.001f)return;
        var basePoint=center+Vector2.Down*103;
        for(int j=-2;j<=2;j++)
        {
            var tip=basePoint+new Vector2(j*62,-570)*f;
            var foot=basePoint+Vector2.Right*j*7;
            Quad(foot-Vector2.Right*8,foot+Vector2.Right*8,tip+Vector2.Right*33,tip-Vector2.Right*33,
                j==0?White:Gold,glow*(j==0?.81f:.39f));
            Line(foot,tip,White,3,glow);
        }
        for(int j=0;j<7;j++)
        {
            float travel=Sat((t-.14f)*1.58f-j*.033f);
            var p=basePoint+new Vector2((j%2==0?-1:1)*(32+74*travel),-445*travel);
            Note(p,glow,.72f+j*.068f);
        }
        Sweep(basePoint,129*f,29*f,.02f,t*7,5.8f,7,Gold,a);
        Star(basePoint,Gold,108*glow,a);
    }

    void SigilCard(Vector2 p,float tilt,float scale,float flip,Color hue,float a)
    {
        if(a<.004f || scale<.02f)return;
        var x=V(tilt)*scale*Max(.055f,Abs(flip));
        var y=Cross(V(tilt))*scale;
        var w=x*34;
        var h=y*48;
        Quad(p-w-h,p+w-h,p+w+h,p-w+h,Midnight,a);
        Quad(p-w*.87f-h*.91f,p+w*.87f-h*.91f,p+w*.87f+h*.91f,p-w*.87f+h*.91f,hue,a*.64f);
        ink.DrawPolyline([p-w-h,p+w-h,p+w+h,p-w+h,p-w-h],Alpha(Honey,a),2.5f*scale,true);
        Quad(p-x*22,p-y*34,p+x*22,p+y*34,Midnight,a*.9f);
        Quad(p-x*13,p-y*21,p+x*13,p+y*21,hue,a);
        for(int i=-1;i<=1;i+=2)Line(p+y*(37*i)-x*21,p+y*(37*i)+x*21,Honey,1.8f,a);
        Star(p,hue,20*scale*Abs(flip),a,tilt);
    }

    void CoinCard(float t)
    {
        float f=Sat((t-Min(beat,6)*.028f)/.82f);
        if(f<=0 || f>=1)return;
        float a=Ease(f*10)*(1-Ease((f-.84f)/.16f));
        var end=target;
        if(LiveEnd!=null)try{end=LiveEnd();}catch(System.Exception){LiveEnd=null;}
        var high=source+new Vector2(59+beat%6*69,-225-36*Sin(beat*1.1f));
        var p=source.Lerp(high,1-Pow(1-Sat(f*2),3)).Lerp(end,Ease((f-.48f)/.52f));
        float turn=f*15;
        var hue=Color.FromHsv(power,.61f,.89f);
        if(f<.43f)
        {
            float w=2+20*Abs(Cos(turn));
            var points=new Vector2[24];
            for(int j=0;j<24;j++)points[j]=p+new Vector2(w*Cos(j*PI/12),23*Sin(j*PI/12)).Rotated(-.34f);
            ink.DrawColoredPolygon(points,Alpha(Bronze,a));
            ink.DrawPolyline([..points,points[0]],Alpha(Honey,a),3,true);
            Line(p+Vector2.Up*15,p+Vector2.Down*15,Gold,w*.86f,a);
            Flare(p,Vector2.Up,90*(1-f),5,Gold,a*.7f);
        }
        else
        {
            float k=Sat((f-.43f)*4);
            var d=(end-high).Normalized();
            Flare(p,d,Min(p.DistanceTo(high),175),10,hue,a*.71f);
            SigilCard(p,.18f*Sin(beat*3+turn),.66f+.47f*Sin(k*PI),Sin(PI*.5f*Sat(k*2)),hue,a);
        }
        Star(p,Gold,79*Sat(1-Abs(f-.43f)*11),a);
    }

    void Borrow(float u,float t)
    {
        float a=1-t, gather=Ease(u*2.45f), strike=Sat((u-.4f)/.6f);
        if(power>0 && gather<1)
        {
            var x=Vector2.Right*74;
            var y=Vector2.Down*97;
            var p=source+Vector2.Down*44;
            Glow([p-x-y,p+x-y,p+x+y,p-x+y,p-x-y],Gold,3,Sin(PI*gather));
        }
        if(gather>0 && u<.67f && source.DistanceTo(Pivot)>1)
        {
            for(int j=-1;j<=1;j++)
            {
                var path=new Vector2[21];
                for(int i=0;i<=20;i++)
                {
                    float f=gather*i/20f;
                    path[i]=source.Lerp(Pivot,f)+new Vector2(41*j,-72)*Sin(PI*f);
                }
                Glow(path,Gold,j==0?4:2,1-Ease((u-.39f)*4));
                Star(path[20],Gold,31,1-u);
            }
        }
        Star(Pivot,Gold,104*gather,Sat(1-strike*1.8f));
        var p1=Pivot.Lerp(target,strike*strike)+Vector2.Up*Sin(strike*PI)*39;
        if(strike>0)
        {
            var d=(p1-Pivot).Normalized();
            float length=Min(510,Pivot.DistanceTo(p1))*a;
            Flare(p1,d,length,27,Gold,a);
            Flare(p1,d,length,7,White,a);
            if(length>2)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    var edge=p1-d*length*.37f+Cross(d)*s*44;
                    Glow([p1-d*length,edge,p1],Honey,2.2f,a*.85f);
                }
            }
            Star(p1,Gold,73*a,a,-.45f);
        }
        if(t>0)
        {
            var axis=new Vector2(-.27f,1).Normalized();
            var side=Cross(axis);
            for(int i=-2;i<=2;i++)
            {
                var tip=target+side*i*17*a;
                Flare(tip,axis,(432-Abs(i)*67)*a,14*a,i==0?White:Gold,a*.8f);
            }
            Burst(target,Gold,t,227,22);
            Sweep(target+Vector2.Down*93,207*(1-a*a),38*(1-a*a),0,4*t,5.8f,14,Gold,a);
            Star(target,Gold,143*a,a,-1.19f);
        }
    }

    void Mirror(float u,float t)
    {
        float a=Ease(u*4)*(1-t);
        var p=source.Lerp(target,u*(2-u))+Vector2.Up*18*Sin(u*PI);
        for(int j=0;j<3;j++)
        {
            float radius=(91+j*16)*(1-.88f*t);
            Sweep(p,radius,146,.13f,j*2.094f+u*3+t*4,2.2f,5,Plum,a);
            Sweep(p+Vector2.Down*106,radius,22,0,j*2.094f-u*5,2.6f,4,Ice,a);
        }
        Star(p+new Vector2(58,-76),LilacGlow,65*u,a);
    }

    void Prism(float u,float t)
    {
        float f=Sat((u-.61f)/.39f),a=1-t;
        if(f<=0)return;
        var d=(target-source).Normalized();
        var p=source.Lerp(target,f*f);
        float len=Min(460,p.DistanceTo(source))*a;
        Flare(p,d,len,19,Plum,a*.73f);
        Flare(p,d,len,4,LilacGlow,a);
        var n=Cross(d);
        for(int j=-1;j<=1;j+=2)
            Flare(p+n*9*j,d,len*.62f,2.4f,Ice,a);
        Star(p,Plum,70*a,a,d.Angle());
        if(t>0)
        {
            Star(target,Ice,117*a,a,-.87f);
            Burst(target,Plum,t,152,17);
        }
    }

    void Fold(float t)
    {
        float f=Ease((t-.26f)/.7f),a=1-Ease((t-.82f)/.18f);
        var p=source.Lerp(target,f)+Vector2.Up*(52*Sin(PI*f));
        var dir=(target-source).Normalized();
        Flare(p,dir,Min(222,p.DistanceTo(source)),13,Plum,a);
        for(int i=-1;i<=1;i+=2)
            Flare(p+Cross(dir)*11*i,dir,Min(160,p.DistanceTo(source)),3,Ice,a);
        if(t<.44f)
            SigilCard(p,-.32f*t,1.27f*(1-f),Ease(t*5),Plum,Sin(PI*t/.44f));
        Star(p,LilacGlow,47,a,-.6f);
        if(f>.78f)Star(target,Plum,65,Sin((f-.78f)*PI/.22f));
    }
}
