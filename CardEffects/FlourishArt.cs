using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt(Node2D ink, Motif kind, Vector2 source, Vector2 target, int beat, int total, float power)
{
    static readonly Color Aqua = new("46e5eb"), Gold = new("ffb837"), Ice = new("80cfff"),
        Plum = new("b659ff"), Rose = new("ff4582"), White = new("fff9da"), Dark = new("211534");
    static float Sat(float x) => System.Math.Clamp(x, 0, 1);
    static Vector2 V(float a) => Vector2.FromAngle(a);
    static Color Alpha(Color color, float a) => new(color, Sat(a));
    void Line(Vector2 p, Vector2 q, Color c, float w, float a)
        => ink.DrawLine(p, q, Alpha(c, a), w, true);
    void Glow(Vector2[] path, Color color, float w, float a)
    {
        ink.DrawPolyline(path, Alpha(color, a * .12f), w * 5, true);
        ink.DrawPolyline(path, Alpha(color, a * .72f), w * 1.9f, true);
        ink.DrawPolyline(path, Alpha(White, a), w * .82f, true);
    }
    void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color hue, float opacity)
        => ink.DrawColoredPolygon([a,b,c,d], Alpha(hue, opacity));
    void Star(Vector2 p, Color tint, float r, float a, float angle = 0)
    {
        if (r < 1 || a <= 0) return;
        for (int j = 4; j > 0; j--)
            ink.DrawCircle(p, r * j * .15f, Alpha(tint, a * .095f));
        var d = V(angle) * r;
        var n = d.Rotated(PI / 2);
        Quad(p+d,p+n*.085f,p-d,p-n*.085f,White,a);
        Quad(p+n*.57f,p-d*.085f,p-n*.57f,p+d*.085f,White,a);
    }

    public float Duration => kind switch
    {
        Motif.HeartGift or Motif.HeartRot => .73f,
        Motif.Ascend => .62f,
        Motif.Zenith => .72f,
        Motif.Spend => .79f,
        Motif.Borrow => .39f,
        Motif.Mirror => .36f,
        Motif.Prism => .32f,
        Motif.Fold => .48f,
        Motif.Clot => power <= 2 ? .54f : 1.08f,
        Motif.Drowse => 1.03f,
        Motif.Rebound => .43f,
        Motif.Ward => .87f + power,
        Motif.Rift => .47f,
        Motif.Shadow => .32f,
        Motif.Glint => .32f,
        Motif.Drain => .32f,
        Motif.Lock => .71f,
        Motif.Wheel => .41f,
        Motif.Nova => .48f,
        Motif.Halo => .70f,
        Motif.Well => power > 4 ? .23f : .33f,
        Motif.Bind or Motif.Stitch => .64f,
        Motif.Shatter when beat+1 == total => .56f,
        Motif.Shatter => .30f,
        Motif.Garrote => .46f,
        Motif.Die => .68f,
        Motif.Blight or Motif.BlightHit => .48f,
        Motif.Beat => .58f,
        Motif.Shield => .42f,
        Motif.Storm => .56f,
        Motif.Reagent => .77f,
        Motif.Transfer => .54f,
        Motif.Shuffle => .46f,
        Motif.Score => .51f,
        Motif.Surgery => .32f,
        Motif.Bell or Motif.Soul => .56f,
        Motif.Wanted => .84f,
        Motif.Bounty => .66f,
        Motif.Coins => .76f,
        Motif.Gild => .45f,
        Motif.Page => .40f,
        _ => .44f
    };

    public void Draw(float u, float age)
    {
        float t = Sat(age / Duration);
        if (t >= 1) return;
        switch (kind)
        {
            case Motif.HeartGift: case Motif.HeartRot: Heart(t); break;
            case Motif.Ascend: case Motif.Zenith: Ascent(t); break;
            case Motif.Spend: CoinCard(t); break;
            case Motif.Borrow: Borrow(u,t); break;
            case Motif.Mirror: Mirror(u,t); break;
            case Motif.Prism: Prism(u,t); break;
            case Motif.Fold: Fold(t); break;
            case Motif.Clot: Clot(t); break;
            case Motif.Drowse: Drowse(t); break;
            case Motif.Rebound: Rebound(u,t); break;
            case Motif.Ward: Ward(Sat((age-power)/.87f)); break;
            case Motif.Rift: Rift(t); break;
            case Motif.Shadow: Shadow(t); break;
            case Motif.Glint: Glint(t); break;
            case Motif.Drain: Drain(t); break;
            case Motif.Lock: Lock(t); break;
            case Motif.Wheel: Wheel(u,t); break;
            case Motif.Nova: Nova(u,t); break;
            case Motif.Halo: Halo(t); break;
            case Motif.Well: Well(u,t); break;
            case Motif.Garrote: Wire(u, t); break;
            case Motif.Shatter: Fracture(u, t); break;
            case Motif.Page: Pages(u, t); break;
            case Motif.Rhapsody: Music(u, t); break;
            case Motif.Stitch: Stitches(t); break;
            case Motif.Die: Die(u,t); break;
            case Motif.ToolTrail: ToolTrail(t); break;
            case Motif.Blight: Blight(u,t); break;
            case Motif.BlightHit: BlightHit(u,t); break;
            case Motif.Beat: Drum(u,t); break;
            case Motif.Shield: Shield(u,t); break;
            case Motif.Storm: Storm(u,t); break;
            case Motif.Slide: Glissando(u,t); break;
            case Motif.ReturnNote: Melody(u,t); break;
            case Motif.Score: Staff(t); break;
            case Motif.Shuffle: Cards(u,t); break;
            case Motif.Transfer: Miasma(u,t); break;
            case Motif.Reagent: Flask(u,t); break;
            case Motif.Surgery: Incision(u,t); break;
            case Motif.Wanted: Warrant(u,t); break;
            case Motif.Bounty: Collection(t,true); break;
            case Motif.Bell: FuneralBell(u,t); break;
            case Motif.Soul: Spirit(u,t); break;
            case Motif.Gild: GoldStrike(u,t); break;
            case Motif.Coins: Collection(t,false); break;
            default: Thread(t); break;
        }
    }


    // The remaining pages stay visible until the next actual hit takes over the orbit.
    public bool HandedOff { get; set; }
    static float Ease(float x) { x = Sat(x); return x*x*(3-2*x); }
    static Vector2 Cross(Vector2 d) => new(-d.Y,d.X);
    static readonly Color Cobalt = new("4465ea"), Scarlet = new("ff2838");
    void Flare(Vector2 p, Vector2 d, float length, float width, Color c, float a)
    {
        if (length < .3f || width < .05f || a <= .001f) return;
        var n = Cross(d) * width;
        var q = p - d*length;
        var m = p.Lerp(q,.21f);
        Quad(q,m+n,p,m-n,c,a);
    }
    void Sweep(Vector2 p, float rx, float ry, float tilt, float angle, float span,
        float w, Color color, float a)
    {
        if (a < .005f || Abs(span) < .01f || w < .1f || Min(rx,ry)<2) return;
        w=Min(w,Min(rx,ry)*.42f);
        const int steps = 22;
        var path = new Vector2[steps*2];
        for (int j=0;j<=steps;j++)
        {
            float x=j/(float)steps, theta=angle+span*x;
            var d=V(theta);
            var m=p+new Vector2(rx*d.X,ry*d.Y).Rotated(tilt);
            var off=new Vector2(ry*d.X,rx*d.Y).Normalized().Rotated(tilt)*(w*Sin(x*PI)*x);
            path[j]=m+off;
            if(j>0 && j<steps) path[steps*2-j]=m-off;
        }
        ink.DrawColoredPolygon(path,Alpha(color,a));
    }
    void Burst(Vector2 p,Color tint,float t,float size,int count,float bias=0)
    {
        float a=1-t, s=1-a*a*a;
        for(int i=0;i<count;i++)
        {
            float seed=i*31.4f+beat*1.7f;
            var d=V(i*2.4f+beat*.8f);
            var m=p+(d+Vector2.Right*bias)*((.58f+.37f*Sin(seed*3.6f))*size*s)
                +Vector2.Down*(t*t*size*.27f);
            Flare(m,d,(16+12*Cos(seed*.7f))*a+2,(i%3==0?4.5f:2)*a,
                i%4==0?White:tint,a);
        }
        Star(p,tint,size*.55f*a*a*a,a*a,-.38f+beat*.63f);
    }

    // A tilted book leaf with a turned corner, spine, ink strokes and a blue underside.
    void Leaf(Vector2 p, Vector2 d, float scale, float opening, float a)
    {
        if (a<.02f || scale<.03f) return;
        var x=d*scale*(51-19*opening);
        var y=Cross(d)*scale*(3+20*opening);
        var l=p-x; var r=p+x;
        Quad(l-y,l+y,r+y,r-y,Cobalt,a);
        var fold=r-y*.52f;
        var corner=r-y-x*.36f;
        ink.DrawColoredPolygon([l-y,l+y,r+y,fold,corner],Alpha(White,a));
        Quad(l-y,l+y,l+y+x*.16f,l-y+x*.16f,Ice,a);
        Line(l-y,corner,White,2.3f,a);
        Line(corner,fold,Ice,3,a);
        if(opening<.35f) return;
        for(int j=-2;j<=2;j++)
        {
            var row=y*(j*.28f);
            Line(l+x*.33f+row,r-x*(.28f+.14f*Sin(j*2))+row,Dark,scale*1.6f,a*.7f);
        }
    }
    void Pages(float u,float t)
    {
        int n=System.Math.Clamp(total,1,12);
        float spin=beat==0 ? Sat(u/.632f) : 1;
        float phase=beat==0 ? Sat((u-.632f)/.368f) : u;
        float orbit=beat+phase;
        float radius=Ease(spin*1.65f)*(1+.1f*Sin(PI*spin));
        float rotation=-4.9f*(1-spin*spin*(2-spin))+orbit*1.32f;
        const float tilt=.18f;
        Vector2 Pos(float angle,float r) => source+new Vector2(62*Cos(angle),143*Sin(angle)).Rotated(tilt)*r;
        int end=System.Math.Min(total,beat+n);
        float hold=HandedOff ? 0 : 1-Ease(t*3);
        if (hold>0 && radius>.015f)
        {
            float light=hold*(beat+1==total?1-Ease(phase):1);
            for(int j=0;j<3;j++)
            {
                float a=rotation+j*2.094f;
                Sweep(source,62*radius,143*radius,tilt,a-2.04f,2,4,Ice,.83f*light);
                Sweep(source,68*radius,157*radius,tilt,a-1.9f,1.35f,2,Cobalt,light);
                Star(Pos(a,radius),Ice,14*radius,light);
            }
            // Negative depth first, then the near side. Page indices persist between hits.
            for(int side=-1;side<=1;side+=2)
            for(int i=beat;i<end;i++)
            {
                if(i==beat && phase>0) continue;
                float a=rotation+i*2*PI/n;
                float z=Cos(a);
                if ((z<0?-1:1)!=side) continue;
                float size=radius*(.87f+.30f*z);
                var p=Pos(a,radius);
                for(int j=1;j<=3;j++)
                {
                    var ghost=Pos(a-j*.10f,radius);
                    Flare(p,(p-ghost).Normalized(),ghost.DistanceTo(p),size*(12-j*2),Ice,.18f*hold);
                }
                Sweep(source,62*radius,143*radius,tilt,a-.85f,.85f,10,Ice,.47f*hold);
                Leaf(p,V(-.36f+.53f*Sin(a)),size,.8f+.18f*Sin(a*2),hold*(.8f+.2f*z));
            }
        }
        if(phase<=0) return;
        float angle=beat*(1.32f+2*PI/n);
        var from=Pos(angle,1);
        var dir=(target-from).Normalized();
        float fly=phase*(.32f+.68f*phase);
        var head=from.Lerp(target,fly);
        float fade=1-Ease(t*4.6f);
        if(fade>0)
        {
            float length=Min(355,from.DistanceTo(head))*fade;
            for(int j=-2;j<=2;j++)
            {
                var tip=head+Cross(dir)*(j*6);
                Flare(tip,dir,length*(1-.11f*Abs(j)),j==0?17:3,Cobalt,.6f*fade);
                Flare(tip,dir,length*(1-.17f*Abs(j)),j==0?6:1.5f,Ice,fade);
            }
            float turn=Ease(phase*2.6f);
            float size=(.87f+.30f*Cos(angle))*(1-turn)+(1+.32f*phase)*turn;
            float opening=(.8f+.18f*Sin(angle*2))*(1-turn);
            float alpha=(.8f+.2f*Cos(angle))*(1-turn)+turn;
            var face=V(-.36f+.53f*Sin(angle));
            Leaf(head,face.Rotated(face.AngleTo(dir)*turn),size,opening,fade*alpha);
            Star(head+dir*44,Ice,36,phase*fade);
        }
        if(u<1) return;
        float theta=beat%2==0 ? -.91f : .87f;
        var edge=V(theta);
        var tipSlash=target+edge*(145*Ease(t*4));
        Flare(tipSlash,edge,270*(1-t),15*(1-t),Cobalt,1-t);
        Flare(tipSlash,edge,245*(1-t),5*(1-t),White,1-t);
        Burst(target,Ice,t,163,15,.45f);
        for(int i=0;i<6;i++)
        {
            var p=target+V(2.4f*i)*(115*Sqrt(t))+Vector2.Down*(70*t*t);
            Flare(p,V(i*3+9*t),18,6,i%2==0?White:Dark,1-t);
        }
    }

    void Wire(float u,float t)
    {
        float throwOut=1-Pow(1-Sat(u*1.62f),2.5f);
        float snap=Pow(Sat((u-.58f)/.42f),3);
        float release=Ease(t*1.75f);
        int pairs=1+(int)System.Math.Clamp(power,0,5);
        float width=122-76*snap+48*release;
        for(int side=-1;side<=1;side+=2)
        {
            var hand=source+Vector2.Down*(side*(16+24*snap));
            for(int j=0;j<pairs;j++)
            {
                float angle=side*(.51f+j*.087f-.9f*snap);
                float a=(j==0?1:.67f)*(1-release);
                var path=new Vector2[33];
                for(int i=0;i<=32;i++)
                {
                    float f=i/32f;
                    var p=hand.Lerp(target+V(angle)*width,f);
                    p.Y+=side*Sin(PI*f)*(1-snap)*(96+10*j)*Sin(4.7f*u-2.6f*f);
                    p.Y+=side*Sin(f*PI*5+t*21)*Sin(f*PI)*t*(1-release)*105;
                    path[i]=hand.Lerp(p,throwOut*(1-release));
                }
                if(a>0) Glow(path,Aqua,j==0?2.8f:1.2f,a);
                if(j==0) Star(path[32],Aqua,32,a);
            }
            float bind=Ease((u-.30f)*2);
            float orbit=side*(u*6+release*3);
            if(bind>0 && release<1)
            {
                Sweep(target,width,width*.46f,side*.48f,orbit,side*5.7f,9,Aqua,bind*(1-release));
                Sweep(target,width+8,width*.49f,side*.48f,orbit,side*5.4f,3,White,bind*(1-release));
            }
            if(u>=1)
            {
                var d=V(side*.52f);
                var p=target+d*(95+160*Ease(t*2));
                Flare(p,d,300*(1-t),16*(1-t),Aqua,1-t);
                Flare(p,d,284*(1-t),5*(1-t),White,1-t);
            }
        }
        if(u>=1) Burst(target,Aqua,t,178+12*pairs,22);
    }

    void Fracture(float u,float t)
    {
        Color tint=power<0?Scarlet:Gold;
        float force=1+.75f*Sat(power/6);
        bool last=beat+1>=total;
        float side=beat%2==0 ? 1 : -1;
        float drive=u*u*u;
        float radius=200*force;
        var pivot=target+new Vector2(-side*radius*.83f,radius*.56f);
        float angle=side>0?-.594f:PI+.594f;
        float sweep=angle-side*(1-drive)*1.36f+side*(.22f*Ease(t*4));
        var strike=pivot+V(sweep)*radius;
        float a=Ease(u*3)*(1-Ease(t*3.5f));
        if(a>0)
        {
            for(int i=-2;i<=2;i++)
            {
                float r=radius+i*16;
                Sweep(pivot,r,r,0,sweep-side*(1.28f+.14f*i),side*(1.28f+.14f*i),
                    i==0 ? 28 : 5,tint,a*(i==0?.82f:.6f));
            }
            Sweep(pivot,radius,radius,0,sweep-side,side,9,White,a);
            var normal=V(sweep);
            var d=Cross(normal)*side;
            Flare(strike,d,134,27*force,tint,a);
            Flare(strike,d,112,12*force,White,a);
            Star(strike,tint,49*force,a,sweep);
        }
        int arms=System.Math.Min(14,3+(beat+1)*2);
        float fade=HandedOff ? 0 : 1-Ease(t*(last?1.7f:1));
        for(int i=0;i<arms;i++)
        {
            bool fresh=i>=arms-2 || beat==0;
            if(fresh && u<1) continue;
            var dir=V(i*2.4f+.23f);
            float r=(81+28*Sin(i*12.3f))*Sqrt(force)*(fresh?.55f+.45f*Ease(t*6):1);
            var edge=target+dir*r;
            var mid=target+dir.Rotated(.19f)*r*.47f;
            var joint=target+dir.Rotated(-.13f)*r*.62f;
            if(fade>0)
            {
                Vector2[] path=[target,mid,joint,edge];
                ink.DrawPolyline(path,Alpha(Dark,fade),11,true);
                Glow(path,tint,(fresh?4:2.4f)*force,fade);
                Line(mid,mid+dir.Rotated(1.1f)*r*.37f,tint,2,fade);
            }
            if(!last || t<=0) continue;
            var p=edge+dir*(Sqrt(t)*(103+65*Sin(i)))+Vector2.Down*(214*t*t);
            var v=V(i+8*t)*(1-t)*force;
            Quad(p-v*23,p+Cross(v)*8,p+v*12,p-Cross(v)*8,Dark,1-t);
            Line(p-v*23,p+Cross(v)*8,tint,4,1-t);
            Line(p+Cross(v)*8,p+v*12,White,2,1-t);
        }
        if(u<1) return;
        Burst(target,tint,t,(last?224:149)*force,last?28:14);
        float wave=Sqrt(t)*force*(last?235:136);
        for(int i=0;i<3;i++) Sweep(target,wave,wave*.54f,-side*.44f,i*2.1f+t,1.95f,9*(1-t),tint,1-t);
    }
    void Note(Vector2 p, float a, float scale)
    {
        var d = V(-1.34f)*scale;
        var q = p + d*31;
        ink.DrawCircle(p, 8*scale, Alpha(Gold,a));
        Line(p,q,White,3*scale,a);
        Glow([q,q+d.Rotated(2)*11,q+d.Rotated(2.6f)*18],Gold,2*scale,a);
    }


    void Music(float u,float t)
    {
        var center=source+new Vector2(122,-36);
        float travel=Pow(u,1.95f), spin=beat*1.5f+u*3.7f+t*2;
        float a=1-Ease(t*1.65f);
        float radius=(.63f+.47f*Sin(PI*u))*(1-.8f*t);
        var head=center.Lerp(target,travel);
        var axis=(target-center).Normalized();
        var normal=Cross(axis);
        head+=normal*(Sin(PI*travel)*95*(beat%2==0?-1:1));
        if(a>0)
        {
            for(int k=0;k<4;k++)
            {
                Sweep(center,119*radius,119*radius,0,spin+k*1.57f,1.35f,9,Gold,a*.8f);
                Sweep(center,130*radius,130*radius,0,spin+k*1.57f,1,3,White,a*.65f);
            }
            for(int lane=-2;lane<=2;lane++)
            {
                var path=new Vector2[82];
                for(int i=0;i<82;i++)
                {
                    float x=i/81f;
                    var p=center+V(spin+x*10)*(radius*(26+76*x+lane*6));
                    float fly=Ease((x-.48f)/.52f);
                    var q=center.Lerp(head,fly)+normal*(Sin(fly*7-spin)*Sin(fly*PI)*68+lane*11*(1-fly));
                    path[i]=p.Lerp(q,Ease((x-.43f)*5));
                    if(lane==0 && (i==12 || i==30 || i==62 || i==72)) Note(path[i],a,.9f);
                }
                ink.DrawPolyline(path,Alpha(Gold,a*.85f),2.3f,true);
                if(lane==0) Glow(path,Gold,3,a);
            }
            Flare(head,axis,163*travel,14,Gold,a);
            Note(head,a,1.43f);
            Star(head,Gold,48,a,spin);
        }
        if(u<1) return;
        Burst(target,Gold,t,179,16,.42f);
        for(int i=0;i<5;i++)
        {
            float r=(84+36*Sin(i))*Sqrt(t);
            var p=target+V(i*1.26f+beat+t)*r-Vector2.Down*(54*t);
            Note(p,1-t,1.17f-.59f*t);
            Sweep(target,r,r,0,i*1.26f+beat+t-1,.95f,4,Gold,1-t);
        }
    }

    void Stitches(float t)
    {
        float r=(power>0?158:125)*(1-Pow(1-Sat(t*4),3))*(1-.77f*Ease((t-.42f)*2));
        if(r<2) return;
        float a=1-Ease((t-.68f)*3.125f);
        float angle=6*t-2*t*t;
        for(int i=0;i<3;i++)
            Sweep(source,r,r,.2f,angle+i*2.094f,2,8,Plum,a);
        for(int i=0;i<12;i++)
        {
            var d=V(i*PI/6+angle);
            var n=Cross(d);
            var p=source+d*r;
            float s=Ease(t*6-i*.12f);
            if(s==0) continue;
            Glow([p-d*12-n*8,p+d*12+n*8],Plum,2.6f,a*s);
            Glow([p-d*12+n*8,p+d*12-n*8],Plum,2.6f,a*s);
            if(i%3==0)
            {
                var q=source+V(i*PI/6+angle+2.35f)*r;
                Glow([p,p.Lerp(q,s)],Rose,2,a*.85f);
            }
        }
        if(t>.57f) Burst(source,Plum,(t-.57f)/.43f,150,18);
    }

    void Thread(float t)
    {
        bool bind=kind==Motif.Bind;
        Color tint=kind==Motif.Wound?Rose:Plum;
        float a=1-Ease((t-.48f)*1.93f);
        float progress=bind?Ease((t-.1f)*2.65f):1;
        if(progress<=0) return;
        var axis=(target-source).Normalized();
        var normal=Cross(axis);
        float knot=bind?.48f:.32f;
        for(int strand=-1;strand<=1;strand++)
        {
            var path=new Vector2[41];
            for(int i=0;i<=40;i++)
            {
                float x=i*.025f*progress;
                float wave=Sin(x*PI)*(strand*28*Sin(x*12-t*14)-58*(1-t))*(1-.82f*Ease(t/knot));
                path[i]=source.Lerp(target,x)+normal*wave;
            }
            ink.DrawPolyline(path,Alpha(Dark,a),7,true);
            Glow(path,tint,strand==0?3:1.6f,a);
            float speed=Sat(t/knot);
            int index=bind?40:(int)(40*speed);
            for(int j=0;j<7 && index>j;j++)
                Line(path[index-j-1],path[index-j],White,6-j*.7f,a*(1-j*.13f));
            Star(path[index],tint,33,a,t*3);
        }
        if(!bind) Star(target,tint,87*(1-t),a,-.56f);
        if(t>=knot)
        {
            float v=(t-knot)/(1-knot);
            Burst(target,tint,v,128,13);
            for(int i=0;i<3;i++)
                Sweep(target,83*Sqrt(v),87*Sqrt(v),0,i*2.1f+v*4,1.8f,8,tint,1-v);
        }
    }
}
