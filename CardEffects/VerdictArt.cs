using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt
{
    static readonly Color Paper=new("ddbc84"), Burnt=new("7d4b2f"), Print=new("35232a"),
        Ether=new("91dafb"), Night=new("1c2145"), Steel=new("8ea9bb");

    void Incision(float u,float t)
    {
        float cut=beat==0?Sat((u-.60f)/.40f):u;
        float light=(beat==0?Ease(3*u):1)*(1-Ease(t));
        var lamp=target-Vector2.Down*233;
        if(!HandedOff && light>0)
        {
            for(int j=0;j<4;j++)
            {
                var x=Vector2.Right*(46-j*6);
                var y=Vector2.Right*(144-j*21);
                var foot=target+Vector2.Down*104;
                Quad(lamp-x,lamp+x,foot+y,foot-y,Glass,.052f*light);
            }
            Line(lamp,lamp-Vector2.Down*360,Dark,6,light);
            Quad(lamp-new Vector2(51,0),lamp-new Vector2(22,26),lamp+new Vector2(22,-26),lamp+new Vector2(51,0),Indigo,light);
            Line(lamp-Vector2.Right*46,lamp+Vector2.Right*46,White,7,light);
            Halo(lamp,70,Glass,light);
            Sweep(target+Vector2.Down*103,137,24,0,.04f,6.19f,5,Glass,.7f*light);
        }
        if(cut<=0) return;
        float angle=(beat%2==0?-.74f:.75f)+.22f*Sin(beat*3.8f);
        var d=V(angle);
        var n=Cross(d);
        var center=target+n*(14*Sin(beat*4));
        float swing=cut*cut;
        var p=center+d*(-155+155*swing+183*Ease(t*3));
        float a=1-Ease(t*2.8f);
        if(a>0)
        {
            Flare(p,d,127,13,Aqua,a*cut);
            Quad(p,p-d*52+n*9,p-d*73-n*3,p-d*46-n*8,Steel,a);
            Line(p,p-d*52+n*9,White,3,a);
            Line(p-d*61,p-d*122,Dark,9,a);
            Line(p-d*61-n*4,p-d*122-n*4,Steel,2,a);
            Star(p,Glass,41,a,angle);
        }
        if(u<1) return;
        float span=88+35*Ease(t*4);
        Line(center-d*span,center+d*span,Wine,6,1-t);
        Line(center-d*span,center+d*span,White,2,1-t);
        for(int j=0;j<8;j++)
        {
            var q=center+d*(23*j-80);
            float fade=Ease(t*6-j*.31f)*(1-t);
            Line(q-n*9-d*4,q+n*9+d*4,Obsidian,4,fade);
            Line(q-n*8-d*4,q+n*8+d*4,Glass,1.3f,fade);
        }
        Burst(center,Glass,t,106,9);
    }

    // Torn parchment, an ink portrait and a hand-lettered heading. The pin point
    // is fixed in world space while both the paper and the knife recoil around it.
    void Warrant(float u,float t)
    {
        float a=1-Ease((t-.66f)/.34f);
        float open=Ease(u*2.05f);
        var anchor=target-new Vector2(0,93);
        float shake=Sin(t*54)*Exp(-t*9);
        float tilt=-.11f+.13f*shake+.33f*(1-open);
        var pin=anchor+new Vector2(41,-76)*(1-open)+Vector2.Down*(38*(1-a));
        var x=V(tilt); var y=Cross(x);
        Vector2 P(float h,float v)=>pin+x*h+y*(v+87)*open;
        if(open>.01f)
        {
            Vector2[] sheet=[P(-77,-100),P(-33,-96),P(-24,-102),P(66,-97),P(77,-83),
                P(74,-6),P(67,3),P(76,1),P(75,99),P(21,94),P(12,101),P(-34,97),
                P(-40,84),P(-41,98),P(-76,94),P(-73,10),P(-79,4)];
            var shadow=new Vector2[sheet.Length];
            for(int i=0;i<sheet.Length;i++) shadow[i]=sheet[i]+new Vector2(6,8);
            ink.DrawColoredPolygon(shadow,Alpha(Obsidian,a*.58f));
            ink.DrawColoredPolygon(sheet,Alpha(Paper,a));
            ink.DrawPolyline(sheet,Alpha(Burnt,a),3,true);
            if(open>.16f)
            {
                Line(P(-65,-89),P(64,-89),Burnt,2,a);
                Line(P(-65,87),P(64,87),Burnt,2,a);
                string[] letters=["0016325660","063066 1555","06006660","0060 3036","60000666 0353","06004061654606"];
                for(int i=0;i<6;i++)
                foreach(var s in letters[i].Split(' '))
                {
                    var glyph=new Vector2[s.Length/2];
                    for(int j=0;j<glyph.Length;j++)
                        glyph[j]=P(-59+i*20+(s[2*j]-'0')*2.44f,-78+(s[2*j+1]-'0')*3.5f);
                    ink.DrawPolyline(glyph,Alpha(Print,a),3.1f,true);
                }
                Quad(P(-56,-44),P(56,-44),P(56,54),P(-56,54),Burnt,a*.72f);
                for(int j=-4;j<=4;j++) Line(P(-49,j*10+6),P(49,j*10+6),Paper,1,a*.58f);
                ink.DrawColoredPolygon([P(-50,53),P(-41,36),P(-24,27),P(-35,9),P(-25,-24),P(1,-40),
                    P(26,-21),P(34,12),P(23,27),P(43,35),P(51,53)],Alpha(Print,a));
                ink.DrawColoredPolygon([P(-28,2),P(0,-20),P(26,2),P(15,32),P(-12,32)],Alpha(Obsidian,a));
                for(int side=-1;side<=1;side+=2)
                    Line(P(14*side,5),P(5*side,9),Paper,2.3f,a);
                for(int i=0;i<3;i++) Line(P(-49+i*8,64+7*i),P(49-i*8,64+7*i),Print,2.6f,a*.8f);
            }
        }
        float flight=Sat((u-.48f)/.52f);
        if(flight<=0) return;
        var start=source+new Vector2(49,-8);
        var dir=(anchor-start).Normalized();
        var tip=start.Lerp(anchor,Pow(flight,1.42f));
        var d=dir.Rotated(.47f*Ease(t*4)+.22f*shake);
        var n=Cross(d);
        float blade=1-.49f*Ease(t*9);
        if(u<1)
        {
            for(int i=-1;i<=1;i++) Flare(tip+n*i*9,d,Min(266,start.DistanceTo(tip)),i==0?6:1.5f,i==0?Steel:Aqua,.87f);
        }
        else
        {
            tip=anchor;
            for(int i=0;i<9;i++)
            {
                var v=V(i*2.4f);
                Line(anchor+v*3,anchor+v*(11+5*Sin(i*4)),Print,2,a);
                Flare(anchor+v*(90*Sqrt(t))+Vector2.Down*(121*t*t),V(i*3+8*t),16,4,Paper,1-Ease(2*t));
            }
        }
        var hilt=tip-d*(94*blade);
        Quad(tip,hilt+n*14,hilt-d*4,hilt-n*14,Steel,a);
        ink.DrawColoredPolygon([tip,hilt-d*4,hilt+n*14],Alpha(Indigo,a));
        Line(tip,hilt-n*14,White,2.8f,a);
        Line(tip,hilt+n*14,Aqua,2,a);
        Line(hilt,hilt-d*66,Obsidian,16,a);
        for(int j=0;j<6;j++)
        {
            var q=hilt-d*(11+j*8);
            Line(q-n*7,q+n*7-d*5,Steel,2,a);
        }
        Line(hilt-n*22,hilt+n*22,Bronze,8,a);
        Line(hilt-n*20+d*3,hilt+n*20+d*3,Honey,2,a);
        Line(hilt-d*58,hilt-d*68,Honey,13,a);
        Star(tip,Glass,44*(1-Ease(5*t)),a,-.35f);
    }

    void GoldStrike(float u,float t)
    {
        float f=Pow(u,2.2f);
        var d=(target-source).Normalized();
        var n=Cross(d);
        var p=source.Lerp(target,f);
        float a=1-Ease(t*3);
        if(a>0 && f>.001f)
        {
            for(int j=-2;j<=2;j++)
            {
                var line=new Vector2[22];
                for(int i=0;i<=21;i++)
                {
                    float s=i/21f;
                    line[i]=source.Lerp(p,s)+n*(32*Sin(PI*s)*Sin(6*s+u*9+j*.83f));
                }
                Glow(line,j%2==0?Honey:Gold,j==0?4:1,a);
            }
            Star(p,Gold,56,a,u*4);
        }
        if(u<1) return;
        Halo(target,134,Gold,1-t);
        for(int i=0;i<14;i++)
        {
            var v=V(i*2.4f);
            var q=target+v*(Sqrt(t)*(88+27*Sin(i)));
            var w=Cross(v)*9*(1-t);
            Quad(q-v*22,q+w,q+v*18,q-w,i%2==0?Gold:Honey,1-t);
        }
        Burst(target,Honey,t,139,14);
    }

    void Collection(float t,bool bounty)
    {
        int count=bounty?9:System.Math.Clamp(4+(int)Sqrt(power)*2,5,25);
        float a=1-Ease((t-.81f)/.19f);
        if(!bounty) Halo(source,123*(1-t),Gold,1-t);
        for(int i=0;i<count;i++)
        {
            float s=Sat((t-i*.18f/count)/.82f);
            if(s<=0 || s>=1) continue;
            var d=V(i*2.4f);
            var p=source.Lerp(target,Ease(s*s)) + d*((bounty?77:147)*Sin(PI*s)*(1-s))
                -Vector2.Down*((74+41*Sin(i))*Sin(s*PI));
            float k=Min(1,8*s)*a;
            if(bounty)
            {
                Flare(p,(target-source).Normalized(),29*k,4*k,Gold,a);
                Star(p,Honey,14*k,a);
                continue;
            }
            float w=2+9*Abs(Cos(15*s+i));
            var x=V(i+s*4)*k;
            var y=Cross(x);
            var coin=new Vector2[12];
            for(int j=0;j<12;j++) coin[j]=p+x*(w*Cos(j*PI/6))+y*(12*Sin(j*PI/6));
            ink.DrawColoredPolygon(coin,Alpha(Amber,a));
            Line(p-y*10,p+y*10,Honey,w*.93f,a);
            Star(p-y*8,White,9,a);
        }
        if(t>.68f) Star(target,Gold,64,Sin((t-.68f)*PI/.32f));
    }

    void FuneralBell(float u,float t)
    {
        float a=Ease(u*4)*(1-Ease(t));
        if(a<=0) return;
        var bottom=new Vector2(2*target.X-source.X,source.Y+power);
        Quad(source,new Vector2(bottom.X,source.Y),bottom,new Vector2(source.X,bottom.Y),Night,.48f*a);
        var c=target+Vector2.Up*(104*(1-Ease(u*3))+64*t*t);
        Halo(c,188,Ether,a*.58f);
        float angle=.135f*Sin(u*9)*(1-u);
        var x=V(angle);var y=Cross(x);
        Vector2 P(float h,float v)=>c+x*h+y*v;
        Line(P(0,-76),P(0,-310),Indigo,10,a);
        Line(P(0,-76),P(0,-310),Ice,2,a*.66f);
        ink.DrawCircle(P(0,-79),16,Alpha(Night,a));
        float[] heights=[-81,-71,-51,-19,25,44,57,65];
        float[] widths=[17,39,54,60,69,86,102,102];
        for(int i=0;i<7;i++)
        {
            float l=widths[i],r=widths[i+1],h=heights[i],v=heights[i+1];
            Quad(P(-l,h),P(l,h),P(r,v),P(-r,v),Night,a);
            Quad(P(-l,h),P(-l*.32f,h),P(-r*.32f,v),P(-r,v),new Color("424274"),a);
            Quad(P(-l*.78f,h),P(-l*.57f,h),P(-r*.57f,v),P(-r*.78f,v),Ice,a*.65f);
            for(int j=-1;j<=1;j+=2)Line(P(j*l,h),P(j*r,v),Glass,2,a*.88f);
            if(i==1 || i>=5) Line(P(-l,h),P(l,h),Ice,3,a);
        }
        for(int i=-2;i<=2;i++)
        {
            var p=P(i*21,0);
            Quad(p-y*12,p+x*6,p+y*12,p-x*6,Ether,a*.83f);
        }
        ink.DrawCircle(P(0,72),17,Alpha(Ether,a));
        Star(P(0,72),Glass,68,a);
        for(int i=0;i<3;i++)
        {
            float k=Sat((u-.18f-i*.13f)*1.55f+t);
            Sweep(P(0,64),102+257*k,16+72*k,angle,i*2,5.99f,5,Ether,a*(1-k));
        }
    }

    void Spirit(float u,float t)
    {
        float a=Ease(u*4)*(1-Ease(t*2));
        var mouth=target+Vector2.Down*68;
        var foot=source+Vector2.Down*93;
        for(int i=0;i<3;i++)
            Sweep(foot,116+i*9,26+i*5,-.1f,i*2+4*u,3.8f,5,Ice,a*(1-u));
        if(a<=0) return;
        if (u>.19f && u<1)
        {
            float beam=Sin(PI*(u-.19f)/.81f);
            for(int j=1;j<=3;j++)
            {
                var l=Vector2.Right*(j*15);
                Quad(foot-l,foot+l,mouth+l*.29f,mouth-l*.29f,Ice,beam*.053f);
            }
        }
        for(int i=0;i<17;i++)
        {
            float k=Sat((u-.16f-.024f*i)/.49f+t);
            if(k<=0 || k>=1)continue;
            var start=source+new Vector2(59*Sin(i*5.1f),72*Cos(i*7));
            var p=start.Lerp(mouth,k*k)+new Vector2(48*Sin(k*7+i),-46)*Sin(k*PI);
            float s=Sin(k*PI)*a;
            if(i%2==0)
            {
                var j=p+new Vector2(8,-36)*s;
                ink.DrawCircle(p,9*s,Alpha(Glass,s));
                Line(p,j,Glass,3.5f,s);
                Line(j,j+new Vector2(15,8)*s,Ice,5,s);
            }
            else Flare(p,(mouth-p).Normalized(),29*s,4*s,Ether,s);
            if(i%2!=0) Star(p,Ice,15*s,s);
        }
        Halo(source,113,Ether,a*Sin(u*PI));
    }
}
