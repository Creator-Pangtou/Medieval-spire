using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt
{
    static readonly Color Lime = new("a5f650"), Venom = new("38c681"),
        Bronze = new("b46929"), Indigo = new("37304b"), Teal = new("52f1c4");

    internal static (float fast, float normal) Timing(Motif kind, bool automatic) => kind switch
    {
        Motif.Mirror => (.29f,.46f),
        Motif.Borrow => (.235f,.38f),
        Motif.Rebound => (.116f,.18f),
        Motif.Wheel => (.32f,.51f),
        Motif.Nova => (.21f,.34f),
        Motif.Well => (.10f,.15f),
        Motif.Die when automatic => (.16f,.255f),
        Motif.Die => (.24f,.39f),
        Motif.Blight => (.215f,.35f),
        Motif.Beat => (.205f,.33f),
        Motif.Shield => (.195f,.31f),
        Motif.Storm => (.36f,.59f),
        Motif.Slide => (.14f,.23f),
        Motif.ReturnNote => (.132f,.215f),
        Motif.Shuffle => (.26f,.43f),
        Motif.Transfer => (.255f,.425f),
        Motif.Surgery => (.089f,.145f),
        Motif.Wanted => (.29f,.48f),
        Motif.Bell => (.61f,1.04f),
        Motif.Gild => (.185f,.29f),
        Motif.Reagent => (.26f,.42f),
        _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
    };

    void Halo(Vector2 p,float r,Color hue,float a)
    {
        if (r<1 || a<=0) return;
        for(int i=6;i>0;i--) ink.DrawCircle(p,r*i/6,Alpha(hue,a*(7-i)*.027f));
    }

    static readonly Color Amber = new("ca8d42"), Honey = new("f2cf88"),
        Obsidian = new("100f16"), Slate = new("30303b"), Ash = new("807581");

    void Die(float u,float t)
    {
        float a=1-Ease((t-.63f)/.37f);
        float f=u*(.48f+.52f*u), spin=9.2f*(u-1);
        var dir=(target-source).Normalized();
        Vector2 At(float x) => source.Lerp(target,x)-Vector2.Down*(127*Sin(PI*x));
        var p=At(f)-Vector2.Down*(89*Ease(t*3.8f)+19*t);
        float size=(.56f+.44f*Ease(u*3)+.36f*Sin(t*PI))*(1-.4f*(1-a));
        if(u<1)
        {
            for(int strand=-1;strand<=1;strand++)
            {
                var path=new Vector2[19];
                for(int j=0;j<19;j++)
                {
                    float s=j/18f;
                    path[j]=At(f*(.45f+.55f*s))+Cross(dir)*(strand*22*Sin(s*5+spin)*(1-s));
                }
                if(f>.001f) Glow(path,Amber,strand==0?3:1,u*.8f);
            }
        }
        else Burst(target,Amber,t,170,18);
        Halo(p,106*size,Amber,.37f*a);
        var front=new Vector2[6];
        var rim=new Vector2[6];
        for(int i=0;i<6;i++)
        {
            float theta=i*PI/3-.5f*PI;
            float depth=.75f+.25f*Cos(spin*1.6f);
            front[i]=p+new Vector2(34*Cos(theta)*depth,36*Sin(theta)).Rotated(spin)*size;
            rim[i]=p+V(theta+spin+.18f)*47*size+new Vector2(9*Sin(spin),4)*size;
        }
        // Keep the silhouette and roll; a fixed upper-left light picks out individual bevels.
        var key=new Vector2(-.51f,-.86f);
        for(int i=0;i<6;i++)
        {
            int j=(i+1)%6;
            float light=Sat(.48f+.61f*(rim[i]+rim[j]-p*2).Normalized().Dot(key));
            Color facet=Obsidian.Lerp(Ash,.12f+.83f*light*light);
            Quad(front[i],front[j],rim[j],rim[i],facet,a);
            var left=rim[i].Lerp(front[i],.23f);
            var right=rim[j].Lerp(front[j],.23f);
            Quad(left,right,rim[j],rim[i],Bronze.Lerp(Honey,light),a*(.46f+.54f*light));
            Line(rim[i],rim[j],Amber.Lerp(White,light*light),1.5f,a);
            Line(front[i],rim[i],Obsidian,1.6f,a*.86f);
            if(light>.54f)
                Line(left,left.Lerp(right,.58f),White,1.3f,a*light);
        }
        ink.DrawColoredPolygon(front,Alpha(new Color("211f29"),a));
        for(int i=0;i<6;i++)
        {
            int j=(i+1)%6;
            float light=Sat((front[i]+front[j]-p*2).Normalized().Dot(key));
            ink.DrawColoredPolygon([front[i],front[j],p],Alpha(Slate,a*light));
            Line(front[i],front[j],Obsidian,3,a);
            Line(front[i],front[j],Honey,1.5f,a*light);
        }
        int number=System.Math.Clamp((int)power,1,9);
        if(u<.83f) number=1+((int)(u*16)+number)%9;
        string strokes=number switch
        {
            1=>"023036 1656", 2=>"0110506162050666", 3=>"005061625364655606 2353",
            4=>"501464 5056", 5=>"600003536465561605", 6=>"50100105165664635303",
            7=>"006026", 8=>"13020110506162531304051656656453", _=>"16566561501001021363"
        };
        Vector2 Point(char x,char y)=>p+new Vector2((x-'3')*4.35f,(y-'3')*6.55f).Rotated(spin)*size;
        foreach(var stroke in strokes.Split(' '))
        {
            var points=new Vector2[stroke.Length/2];
            for(int i=0;i<points.Length;i++) points[i]=Point(stroke[i*2],stroke[i*2+1]);
            ink.DrawPolyline(points,Alpha(Obsidian,a),6*size,true);
            ink.DrawPolyline(points,Alpha(Honey,a),3.5f*size,true);
            ink.DrawPolyline(points,Alpha(White,a*.65f),1.2f*size,true);
        }
        Sweep(p,76*size,39*size,-.48f,spin+t*5,4.75f,4,Amber,a);
        Sweep(p,76*size,39*size,-.48f,spin+t*5+2.6f,1.6f,2,Honey,a);
        Star(rim[1],Honey,21*size,a,spin);
    }

    void ToolTrail(float t)
    {
        Vector2 At(float x)=>source.Lerp(target,x)+new Vector2(79,-114)*Sin(PI*x);
        var tail=new Vector2[17];
        float f=Ease(t*1.28f);
        for(int i=0;i<=16;i++) tail[i]=At(f*(t+(1-t)*i/16f));
        if(t>.001f) Glow(tail,Amber,2.6f,1-t);
        Star(At(f),Honey,43,1-Ease((t-.72f)/.28f),t*3);
    }

    void Blight(float u,float t)
    {
        float a=1-Ease(t*1.65f), fire=Sat((u-.48f)/.52f);
        float charge=Ease(u*2.08f)*a;
        var d=(target-source).Normalized();
        var n=Cross(d);
        float clock=u+t*1.5f;
        Halo(source,115*charge,Venom,charge);
        for(int i=0;i<3;i++)
            Sweep(source,29+charge*13,66+charge*42,-.12f,clock*6+i*2.094f,1.95f,9,Lime,charge);
        if(u<.55f) for(int i=0;i<18;i++)
        {
            var v=V(i*2.4f+u*1.5f);
            Flare(source+v*(122*(1-charge)+9),-v,38,3,Lime,Sin(PI*u/.55f));
        }
        Star(source,Lime,89*charge,charge);
        if(fire<=0 || a<=0) return;
        float distance=target.DistanceTo(source);
        var head=source.Lerp(target,1-Pow(1-fire,2));
        float w=(30+10*Sin(19*clock)+23*Sin(PI*fire))*a;
        for(int i=3;i>0;i--)
        {
            var h=n*w*(i*.56f);
            Quad(source-h*.35f,head-h,head+h,source+h*.35f,i==3?Venom:i==2?Lime:White,a*(i==3?.42f:.91f));
        }
        for(int i=0;i<12;i++)
        {
            float s=(clock*1.92f+i*.618f)%1;
            var p=source.Lerp(head,s)+n*((i%2==0?1:-1)*w*(.42f+s)*(1+.36f*Sin(17*s+i)));
            Flare(p,d,Min(210,s*distance*fire),i%3==0?7:3,i%2==0?White:Lime,a);
        }
        // Shear the outline in small fast-moving barbs, leaving a continuous bright core.
        for(int i=0;i<30;i++)
        {
            float s=(i*.382f+clock*(1.25f+.43f*Sin(i*17)))%1;
            float side=i%2==0?1:-1;
            var p=source.Lerp(head,s)+n*(side*w*(.45f+.62f*s));
            float length=Min(46+24*Sin(13*i),s*head.DistanceTo(source));
            var axis=(d+n*(side*(.12f+.33f*Cos(i*4)))).Normalized();
            Flare(p,axis,length,3+2*Sin(23*i),i%3==0?White:Lime,a*.84f);
            var droplet=p+n*side*(11+42*Abs(Sin(4*i+clock*6)))*s;
            Flare(droplet,d,7+12*Abs(Sin(i)),1.8f,i%3==0?Lime:Venom,a);
        }
        if (fire>.03f)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var edge=new Vector2[26];
                for(int j=0;j<26;j++)
                {
                    float q=j/25f;
                    float noise=Sin(j*4.1f-clock*35)+.48f*Cos(j*11+clock*24);
                    edge[j]=source.Lerp(head,q)+n*side*w*(.28f+.37f*q+.19f*noise);
                }
                Glow(edge,Lime,2.7f,a);
            }
        }
        Star(head,Lime,82*a,a);
    }

    void BlightHit(float u,float t)
    {
        float a=1-Ease(t*1.55f);
        var root=new Vector2(target.X,source.Y);
        float f=Ease((u-.78f)/.22f);
        if(f>0 && a>0 && root.DistanceTo(target)>6)
        {
            var p=root.Lerp(target,f);
            Glow([root,root.Lerp(p,.42f)+Vector2.Right*14,p],Lime,11,a);
        }
        if(u<1) return;
        Burst(target,Lime,t,215,21,.58f);
        for(int i=0;i<12;i++)
        {
            var v=V(i*2.4f+beat);
            var p=target+(v+Vector2.Right*.42f)*(Sqrt(t)*(119+59*Sin(9*i)))+Vector2.Down*(182*t*t);
            var q=V(8*t+i)*(1-t)*(10+6*Cos(i));
            Quad(p-q,p+Cross(q)*.52f,p+q*.88f,p-Cross(q)*.46f,Dark,1-t);
            Line(p-q,p+Cross(q)*.52f,Venom,2.4f,1-t);
        }
    }

    void Drum(float u,float t)
    {
        float weight=.78f+.61f*Sat(power/60);
        float strike=Pow(u,3.7f);
        float rebound=Ease(t*3);
        float a=1-rebound;
        float spin=.33f*(1-strike);
        // The four mallets converge on the same downbeat, then recoil together.
        for(int i=0;i<4;i++)
        {
            float angle=PI*.25f+i*PI*.5f+spin;
            var d=V(angle);
            var n=Cross(d);
            var p=target+d*((184+20*Sin(PI*u))*(1-strike)+112*rebound);
            float alpha=Ease(u*3)*a;
            if(alpha>0)
            {
                for(int j=-1;j<=1;j++)
                    Flare(p+n*(j*13),-d,134-Abs(j)*30,8,Teal,alpha*.78f);
                Quad(p-n*7,p+n*7,p+d*108+n*4,p+d*108-n*4,Dark,alpha);
                Line(p-n*7,p+d*108-n*4,White,3,alpha);
                Line(p+n*7,p+d*108+n*4,Gold,2,alpha);
                for(int k=0;k<3;k++) Line(p+d*(33+k*7)-n*6,p+d*(35+k*7)+n*6,Gold,3,alpha);
                Quad(p-d*18-n*20,p-d*18+n*20,p+d*21+n*14,p+d*21-n*14,Bronze,alpha);
                Quad(p-d*18-n*20,p-d*18+n*20,p+d*7+n*15,p+d*7-n*15,White,alpha);
                Line(p+d*14-n*12,p+d*14+n*12,Gold,4,alpha);
                Star(p-d*18,Teal,46,alpha);
            }
            float r=(127-84*strike)*weight;
            Sweep(target,r,r,0,angle+u*3,1.39f,6,Gold,alpha);
        }
        if(u<1) return;
        float radius=(1-Pow(1-t,3))*weight*217;
        for(int j=0;j<3;j++)
        {
            float r=radius*(1-j*.19f);
            for(int i=0;i<4;i++)
                Sweep(target,r,r*.85f,.12f,i*PI*.5f+t*(j+1),1.55f,(17-j*4)*(1-t),
                    j==1?White:Teal,1-t);
        }
        for(int i=0;i<12;i++)
        {
            var d=V(i*PI/6+.26f);
            float size=(i%3==0?154:101)*weight*(1-t);
            Flare(target+d*(size+radius*.46f),d,size,16*(1-t),i%3==0?Teal:Gold,1-t);
        }
        Halo(target,154*(1-t)*weight,Teal,1-t);
        Burst(target,White,t,218*weight,23);
    }

    void Shield(float u,float t)
    {
        float a=1-Ease(3.2f*t);
        float f=Pow(u,1.64f);
        float size=(.79f+.36f*Sat(power/45))*(total>1?.85f:1);
        float spread=total>1?(beat/(float)(total-1)-.5f)*184:0;
        Vector2 At(float x)=>source.Lerp(target,x)+Vector2.Down*(spread*Sin(PI*x));
        var p=At(f);
        float spin=u*10.5f+t*4;
        float tilt=-.36f+Sin(spin)*.15f;
        float width=(.48f+.42f*Abs(Cos(spin)))*size;
        Vector2 Local(float angle,float r)=>p+new Vector2(Cos(angle)*r*width,Sin(angle)*r*size).Rotated(tilt);
        if(a>0)
        {
            for(int j=-2;j<=2;j++)
            {
                var path=new Vector2[16];
                for(int i=0;i<16;i++)
                {
                    float q=i/15f;
                    path[i]=At(f*(.48f+.52f*q))+Vector2.Down*(j*18*size*q+13*Sin(7*q+spin)*q);
                }
                if(f>.002f) Glow(path,Gold,j==0?5:2,a*f);
            }
            Halo(p,97*size,Gold,a);
            var rim=new Vector2[49];
            for(int j=0;j<48;j++) rim[j]=Local(j*PI/24,63);
            rim[48]=rim[0];
            ink.DrawColoredPolygon(rim[..48],Alpha(Bronze,a));
            Glow(rim,Gold,4,a);
            for(int i=0;i<8;i++)
            {
                float z=spin+i*PI/4;
                var l=Local(z-.38f,52); var r=Local(z+.38f,52);
                ink.DrawColoredPolygon([p,l,r],Alpha(i%2==0?Gold:Indigo,a));
                Star(Local(z,57),White,9,a);
                var q=Local(z,80);
                if(i%2==0) Flare(q,(q-p).Normalized(),(q-p).Length(),10*size,White,a);
            }
            for(int j=0;j<3;j++)
                Sweep(p,86*width,86*size,tilt,spin+j*2.094f,1.84f,7,Gold,a);
            Star(p,White,40*size,a,spin);
        }
        if(u<1) return;
        Burst(target,Gold,t,182*size,18);
        for(int i=0;i<4;i++)
        {
            float r=148*size*Sqrt(t);
            Sweep(target,r*.65f,r,.27f,spin+i*PI/2,1.42f,8,Gold,1-t);
        }
    }

    void Storm(float u,float t)
    {
        float rise=Ease(u*1.56f);
        float collapse=Ease((u-.78f)/.22f);
        float open=Ease(4*u)*(1-Ease(t*2.4f));
        float clock=u+t*.86f;
        float density=1-Sat(power/10);
        var basePoint=target+Vector2.Down*114;
        if(open>0)
        {
            Halo(basePoint,126*open,Ice,.65f*open);
            for(int side=-1;side<=1;side+=2)
            {
                var edge=basePoint+new Vector2(95*side*open,-52+27*open);
                var back=new Vector2(10*side,-32);
                Quad(basePoint,edge,edge+back,basePoint+back,Indigo,open);
                Line(basePoint,edge,Cobalt,9,open);
                for(int k=0;k<4;k++)
                {
                    var q=edge-Vector2.Down*(k*5+12*Sin(k+clock*12)*open);
                    Quad(basePoint,q,q+back,basePoint+back,k==3?White:Ice,open);
                    Line(basePoint,q,k==3?White:Cobalt,2.4f,open);
                }
            }
        }
        float a=rise*(1-Ease(t*1.45f));
        int leaves=9+(int)(density*20);
        // Draw the far half of the helix behind the wind ribbons.
        for(int side=-1;side<=1;side+=2)
        {
            if(side==1 && a>0)
            {
                for(int i=0;i<11;i++)
                {
                    float h=(i/11f+clock*.64f)%1;
                    float r=(36+h*137)*rise*(1-.87f*collapse)*(1-Ease(t*3));
                    var c=basePoint-Vector2.Down*(h*329*rise+18);
                    Sweep(c,r,r*.31f,-.26f,clock*15+i*2.4f,4.6f,10+h*8,
                        i%3==0?White:Ice,a*(1-h*.55f)*Sat((1-h)*10));
                }
            }
            for(int i=0;i<leaves;i++)
            {
                float h=(i*.618034f+clock*.87f)%1;
                float theta=clock*(12+3*h)+i*1.73f;
                float z=Sin(theta);
                if((z<0?-1:1)!=side) continue;
                float r=(55+146*h)*rise*(1-collapse*.94f)+t*262;
                var p=basePoint+new Vector2(Cos(theta)*r,-h*342*rise+r*(z*.32f-Cos(theta)*.18f));
                p=p.Lerp(target,collapse*.74f*(1-Ease(t*1.9f)));
                var d=V(theta*.67f+clock*5);
                Leaf(p,d,(.36f+.14f*z+.19f*h)*rise,.61f+.33f*Sin(theta),
                    a*(.78f+.22f*z)*Sat((1-h)*7));
            }
        }
        Star(target,Ice,132*collapse,collapse*(1-t),-.46f);
        if(u>=1) Burst(target,Ice,t,247,24);
    }
}
