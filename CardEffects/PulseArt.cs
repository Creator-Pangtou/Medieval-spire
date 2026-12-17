using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt
{
    internal int Wave { get; set; }
    static readonly Color ArcPurple = new("9965fc"), SunGold = new("ffd36b"), Azure = new("318dff");

    void Drain(float t)
    {
        float a = 1-t;
        ink.DrawCircle(source,110*Sin(PI*t),Alpha(Dark,.48f*a));
        for(int j=0;j<13;j++)
        {
            var d=V(j*2.4f+t);
            Flare(source+d*145*a*a,-d,76*a,5*a,Scarlet,a);
        }
        Star(source,Scarlet,98*a,a);
    }

    void Lock(float t)
    {
        float reach=Ease(t*6), flick=Floor(t*23), flash=Sat(1-t*2.8f);
        var axis=Cross((target-source).Normalized());
        if(flash>0 && reach>0)
        {
            var path=new Vector2[29];
            for(int j=0;j<29;j++)
            {
                float x=j/28f;
                path[j]=source.Lerp(target,x*reach)+axis*Sin(x*PI)*(Sin(j*41.7f+flick*3)*32-47);
            }
            Glow(path,ArcPurple,3.6f,flash);
        }
        if(reach<.3f)return;
        float q=Sat((t-.1f)/.9f), a=Sat(q*9)*Sat((1-q)*4);
        float r=74+76*(1-Ease(q*3));
        for(int i=0;i<3;i++)
        {
            float rot=i*2.094f+2.4f*Ease(q*2);
            var arc=new Vector2[17];
            for(int j=0;j<17;j++)
            {
                float angle=rot+j*.17f;
                var d=V(angle);
                arc[j]=target+new Vector2(d.X,d.Y*.42f).Rotated(i==1?-.67f:.58f)
                    *(r+10*Sin(j*13.8f+flick+i));
            }
            Glow(arc,ArcPurple,3*a+1,a);
            Star(arc[13],Plum,27,a);
        }
        for(int i=-1;i<=1;i++)
        {
            var p=target+new Vector2(36*i,-115+15*Abs(i)-20*q);
            Star(p,i==0?Gold:ArcPurple,24,a,.74f);
        }
        Burst(target,ArcPurple,q,160,12);
    }

    void Wheel(float u,float t)
    {
        Color steel=new("dceaff"), alloy=new("889bc1"), shadow=new("7556ad");
        int count=5+(int)Min(power,10);
        float sign=target.X>=source.X?1:-1;
        float roll=Ease(u/.72f), fly=Sat((u-.61f)/.39f), a=1-t;
        var center=source+new Vector2(sign*52,0);
        var d=(target-center).Normalized();
        var blade=center.Lerp(target,fly*fly);
        for(int i=0;i<count;i++)
        {
            float f=i/(float)count, theta=f*Tau+roll*4.9f;
            var rim=center+new Vector2(sign*174*Cos(theta),123*Sin(theta));
            var p=(source+new Vector2(460+f*270,362)).Lerp(rim,Ease(u*3.7f-f*.46f));
            p=p.Lerp(blade,fly*fly);
            var v=new Vector2(-sign*Sin(theta),Cos(theta)).Lerp(d,fly).Normalized();
            var n=Cross(v);
            float opacity=Sat(u*6)*(1-fly*.78f)*a;
            if(opacity<.01f)continue;
            Flare(p,v,76,4,shadow,opacity*.62f);
            Line(p-v*24,p,Dark,8,opacity);
            Line(p-v*23+n*4,p+n*4,steel,1.6f,opacity);
            int teeth=i%3==2?4:1;
            for(int j=0;j<teeth;j++)
            {
                var tip=v.Rotated(j*PI/2);
                var side=Cross(tip);
                float len=teeth==1?37:22;
                Quad(p+tip*len,p+side*10,p-tip*8,p-side*10,Indigo,opacity);
                Quad(p+tip*len,p+side*10,p-tip*8,p+tip*6,alloy,opacity);
                Line(p+tip*len,p-side*10,steel,1.6f,opacity);
            }
            if(i%3==1)Sweep(p+v*11,20,17,v.Angle(),-1,4,6,steel,opacity);
        }
        for(int i=0;i<3;i++)
            Sweep(center,182+i*7,114+i*9,-.12f,i*2.094f+roll*5,2,12,shadow,roll*(1-fly));
        for(int i=0;i<3;i++)
            Sweep(center,185+i*7,117+i*9,-.12f,i*2.094f+roll*5,2,3,steel,roll*(1-fly));
        if(fly<=0)return;
        var edge=blade+d*(220*(1-a*a));
        Flare(edge,d,610*fly*a,40*a,Dark,.8f*a);
        Flare(edge,d,Min(730,blade.DistanceTo(center)+60)*a,27*a,shadow,a);
        Flare(edge,d,530*fly*a,8*a,steel,a);
        Star(edge,steel,90*a,a);
        if(t>0)Burst(target,alloy,t,268,24,1);
    }

    void Nova(float u,float t)
    {
        var center=source+Vector2.Down*105;
        float a=1-t;
        if(beat==0)
        {
            float r=66+110*Ease(u)+1360*Pow(u,5)+550*t;
            for(int i=0;i<6;i++)
            {
                float angle=i*PI/3+u*1.9f;
                Sweep(center,r,r*.235f,0,angle,1.3f,15,SunGold,a);
                var d=V(angle);
                Star(center+new Vector2(d.X,d.Y*.235f)*r,Gold,44,u*a);
            }
            Star(center,SunGold,(72+174*u)*a,a);
            for(int i=0;i<10;i++)
            {
                var v=V(i*PI/5-.14f);
                var m=new Vector2(v.X,v.Y*.235f)*r;
                Flare(center+m,m.Normalized(),m.Length(),13*a,Gold,.68f*a);
            }
        }
        var p=target+Vector2.Down*102;
        if(u<.75f)return;
        float k=Ease((u-.75f)*4)*a;
        var axis=V(-1.35f);
        Flare(p+axis*330*k,axis,335*k,39*k,Gold,.64f*k);
        Flare(p+axis*275*k,axis,280*k,9*k,White,k);
        Star(target,SunGold,133*k,k,-.12f);
        if(t>0)Burst(target,Gold,t,180,15);
    }

    void Halo(float t)
    {
        float a=Sat((1-t)*3)*Sat(t*6), r=90*(.64f+.36f*Sat(t*5));
        for(int i=0;i<4;i++)
        {
            float angle=i*PI/2+t*1.9f;
            Sweep(target,r,r,0,angle,2,5,Gold,a);
            Star(target+V(angle)*r,Gold,30,a,angle);
        }
        Burst(target,SunGold,t,168,12);
    }

    void Well(float u,float t)
    {
        var p=target+Vector2.Down*111;
        float a=1-t, rise=Ease((u-.57f)*2.33f);
        float r=94*u*a;
        for(int i=0;i<3;i++)
        {
            float angle=i*2.094f+u*3+t*5;
            Sweep(p,r,r*.28f,0,angle,2.63f,8,Ice,a);
            var v=V(angle);
            var q=p+new Vector2(v.X,v.Y*.28f)*r;
            if(r>1) Glow([p,p.Lerp(q,.5f)+Vector2.Up*8,q],Azure,2,a);
        }
        const float height=362;
        if(rise<=0)return;
        float h=rise*height*(1-.32f*t);
        float collapse=1-Ease(t);
        float width=rise*collapse;
        if(width<.005f)return;
        float phase=Wave*3.3f+beat*1.5f+t*9;
        Vector2 Stream(float f) => p+new Vector2((Sin(phase+f*8)*13+Sin(f*3+phase)*20)*f*(1-Pow(f,5)),
            -f*h*collapse);
        // Flat ends on the shaft, including the diffuse outer layers.
        for(int j=3;j>0;j--)
        {
            var path=new Vector2[26];
            var half=Vector2.Right*(17*j*width);
            for(int i=0;i<13;i++)
            {
                var m=Stream(i/12f);
                path[i]=m-half;
                path[25-i]=m+half;
            }
            ink.DrawColoredPolygon(path,Alpha(j==1?Ice:Azure,(j==1?.89f:j==2?.41f:.13f)*width));
        }
        for(int j=-2;j<=2;j++)
        {
            var path=new Vector2[16];
            for(int i=0;i<16;i++)
            {
                float f=i/15f;
                float x=j*8+Sin(f*9+phase+j)*9+Cos(i*44+j*12+phase)*4;
                path[i]=Stream(f*(.91f+.085f*Sin(phase+j)))+Vector2.Right*x*width;
            }
            ink.DrawPolyline(path,Alpha(j%2==0?White:Ice,.86f*width),(j==0?11:4)*width,true);
        }
        for(int i=0;i<12;i++)
        {
            float f=(i*.618f+t*.9f)%1;
            float sign=i%2==0?1:-1;
            var dir=new Vector2(sign*(.28f+.21f*Sin(i*17)), -1).Normalized();
            var tip=p+dir*(h*f*.94f)+Vector2.Right*sign*18;
            Flare(tip,dir,Min(92,h*f),5*width,i%3==0?White:Ice,width);
        }
        var ribbon=new Vector2[32];
        for(int j=0;j<32;j++)
        {
            float f=j/31f;
            ribbon[j]=Stream(f)+Vector2.Right*(Cos(f*11-9*t+Wave)*r*(1-.48f*f));
        }
        Glow(ribbon,Ice,4*width+.1f,width);
        Star(p,Azure,121*rise*a,a);
        if(t>0)Burst(target,Ice,t,190,14);
    }
}
