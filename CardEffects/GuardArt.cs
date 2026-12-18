using Godot;
using static System.MathF;

namespace MedievalSpire.CardEffects;

internal sealed partial class FlourishArt
{
    static readonly Color Claret=new("710f26"),Ruby=new("df2542"),Copper=new("eaa051"),
        Shade=new("0c1326"),Sea=new("269998"),Pale=new("bafff5"),Sapphire=new("264bd1");

    static readonly Color DriedBlood=new("340c20"), Pomegranate=new("8f1028"),
        BloodEdge=new("ff5360"), Viridian=new("11af76");

    // A rounded leading edge and a pointed tail, with a small painted reflection.
    void BloodBead(Vector2 p,Vector2 travel,float r,float stretch,float a)
    {
        if(r<.55f || a<.01f)return;
        var x=travel*r;
        var y=Cross(x);
        var tail=p-x*(1.13f+stretch);
        ink.DrawCircle(p,r*1.47f,Alpha(Ruby,a*.14f));
        ink.DrawCircle(p,r*1.1f,Alpha(DriedBlood,a));
        Quad(tail,p+y,p+x,p-y,Claret,a);
        ink.DrawCircle(p,r*.91f,Alpha(Claret,a));
        ink.DrawCircle(p+Vector2.Up*r*.13f,r*.76f,Alpha(Pomegranate,a));
        if(r<3)return;
        Quad(p-x*(1+stretch*.76f),p+y*.6f,p+x*.54f,p-y*.24f,Ruby,.74f*a);
        var shine=p+new Vector2(-.33f,-.41f)*r;
        ink.DrawCircle(shine,r*.23f,Alpha(BloodEdge,a));
        ink.DrawCircle(shine+Vector2.Up*r*.07f,r*.12f,Alpha(White,a*.87f));
    }

    void Clot(float t)
    {
        var chest=source+new Vector2(7,-5);
        int n=(int)power;
        bool small=n<=2;
        float fade=1-Ease((t-.76f)/.24f);
        for(int j=0;j<n;j++)
        {
            int i=(beat+j)%8, row=i/2;
            float s=i%2==0?-1:1;
            float delay=small?j*.058f:row*.04f+(s>0?.024f:0);
            float f=Sat((t-delay)/(small?.51f:.61f));
            if(f<=0)continue;
            var seam=chest+new Vector2(4-row*3,-34+row*23);
            var socket=seam+new Vector2(s*(34-row*4),-10);
            float angle=(i%2==0?PI:0)+s*(.84f-row*.64f);
            Vector2 Track(float phase)
            {
                float lift=Ease(phase*1.9f), join=Ease((phase-.31f)/.69f);
                float theta=angle-.49f*(1-lift)-.34f*join;
                var orbit=chest+new Vector2((141+13*Sin(i*11))*Cos(theta),
                    120*Sin(theta)+32*(1-lift));
                return orbit.Lerp(socket,join);
            }
            float flash=1-Ease((f-.76f)/.24f);
            if(flash>.001f)
            {
                var p=Track(f);
                var d=(Track(Min(f+.012f,1))-Track(Max(0,f-.012f))).Normalized();
                if(d==Vector2.Zero)d=Vector2.Up;
                float swell=Ease(f*5)*flash;
                float pull=Sin(PI*Sat((f-.3f)/.66f));
                var trail=new Vector2[8];
                for(int m=0;m<8;m++)trail[m]=Track(Max(0,f-.026f*m));
                if(f>.2f)ink.DrawPolyline(trail,Alpha(Ruby,pull*.46f),3.2f,true);
                BloodBead(p,d,(9+2*Cos(i*6.8f))*swell,pull*2.3f,swell);
                for(int m=1;m<=2;m++)
                {
                    var q=Track(Max(f-.08f*m,0))+Cross(d)*((m==1?13:-14)*swell)-d*(8*m);
                    BloodBead(q,d,(5.8f-m)*swell,pull,swell);
                }
            }

            // The droplet spreads out along the bevel before the dark shell sets.
            float set=Ease((t-delay-(small?.34f:.417f))/.18f);
            if(set<.005f)continue;
            float a=fade*Sat(set*4);
            float reach=(row==0?73:68-row*8)*s;
            Vector2 Plate(float x,float y) => socket.Lerp(seam+
                new Vector2(x*reach,y-x*(s>0?21:11)),set);
            var root=Plate(0,0);
            var rim=Plate(1,-8);
            var corner=Plate(.87f,16);
            var tip=Plate(.04f,31);
            var crest=Plate(.53f,-3);
            ink.DrawColoredPolygon([root,crest,rim,corner,Plate(.42f,20),tip],Alpha(DriedBlood,a));
            Quad(root,crest,rim,Plate(.7f,7),Claret,a);
            Quad(root,Plate(.7f,7),corner,Plate(.04f,25),Pomegranate,a);
            Quad(Plate(.04f,3),Plate(.45f,4),rim,Plate(.33f,12),Ruby,a*.58f);
            Quad(Plate(.04f,25),Plate(.38f,16),corner,Plate(.34f,20),Claret,a);
            Line(root,crest,BloodEdge,1.9f,a);
            Line(crest,rim,Ruby,2.3f,a);
            Line(root,tip,Copper,1.25f,a*.68f);
            Line(rim,corner,Copper,1.25f,a*.6f);
            float heat=Sin(PI*set);
            Star(socket,Scarlet,38*heat,a*heat,-.25f*s);
            if(row==1 || row==0&&s>0)
            {
                var m=Plate(row==1?.46f:.72f,9);
                var x=V(-.53f*s)*set*8;
                var y=Cross(x)*1.23f;
                Quad(m-x*1.4f,m-y*1.35f,m+x*1.4f,m+y*1.35f,DriedBlood,a);
                Quad(m-x,m-y,m+x,m+y,Sea,a);
                Quad(m-x,m-y,m+x,m,Viridian,a);
                Quad(m-y,m+x,m+y,m,Sea,a*.54f);
                Line(m-x,m-y,Pale,1.25f,a*.7f);
                Line(m-y,m+x,Teal,1.1f,a*.87f);
                Star(m-y,Teal,6*set,a*.82f);
            }
        }
        if(n<3)return;
        float seal=Ease((t-.61f)*9)*fade;
        if(seal<.005f)return;
        var core=chest+new Vector2(1,-4);
        var vertical=V(1.72f)*seal;
        var across=Cross(vertical);
        Quad(core-vertical*47,core+across*10,core+vertical*68,core-across*10,DriedBlood,seal);
        Quad(core-vertical*42,core+across*7,core+vertical*60,core-across*7,Ruby,seal);
        Line(core-vertical*36,core+vertical*52,BloodEdge,1.45f,seal);
        Star(core,Scarlet,34*seal,seal*.74f,-.29f);
        if(t>.72f)
        {
            float f=(t-.72f)/.28f;
            for(int j=0;j<12;j++)
            {
                var d=V(j*2.4f);
                var q=core+d*(53+35*f)+Vector2.Up*(47*f*f);
                BloodBead(q,Vector2.Up,3.8f*(1-f),1,1-f);
            }
        }
    }

    void Drowse(float t)
    {
        for(int i=0;i<3;i++)
        {
            float f=Sat((t-i*.139f)/.722f);
            float alpha=Ease(f*5)*(1-Ease((f-.58f)/.42f));
            if(alpha<.005f)continue;
            var p=target+new Vector2(14+25*i+6*Sin(4*f+i),-14-16*i-40*f);
            float size=(7.5f+2.7f*i)*(.77f+.23f*Ease(f*4));
            var x=V(-.17f+.08f*Sin(5*f+i))*size;
            var y=Cross(x)*1.11f;
            Vector2[] letter=[p-x-y,p+x-y,p-x+y,p+x+y];
            ink.DrawPolyline(letter,Alpha(Shade,.87f*alpha),size*.65f,true);
            ink.DrawPolyline(letter,Alpha(Ice,alpha),size*.4f,true);
            ink.DrawPolyline(letter,Alpha(Pale,alpha),size*.23f,true);
        }
    }

    static readonly Color OldGold=new("a66b27"), Solar=new("ffce5c"), LightGold=new("ffe7a0");

    void Rebound(float u,float t)
    {
        var d=(target-source).Normalized();
        if(d==Vector2.Zero)d=Vector2.Right;
        var n=Cross(d);
        float kick=Ease((u-.26f)/.28f), flight=Sat((u-.4f)/.6f);
        float force=Sat(total/22f), a=1-t;
        float dent=Sin(PI*Sat(u/.52f));
        float hold=(1-Ease((t-.24f)/.58f))*(.76f+.24f*Ease(u*5));
        var shield=source+d*(130-31*dent+14*kick);
        // Foreshortened kite shield. Only the edge is solid; light flows through the face.
        var side=d*(.94f+.1f*kick);
        var vertical=n+d*(.105f+.045f*dent);
        Vector2 At(float x,float y)=>shield+side*x+vertical*y;
        var sun=At(4-21*dent,-13);
        Vector2[] border=[At(3,-139),At(69,-80),At(64,-22),At(51,39),
            At(28,99),At(3,145),At(-30,93),At(-57,33),At(-73,-32),At(-78,-81)];
        ink.DrawColoredPolygon(border,Alpha(Solar,hold*(.105f+.065f*dent)));
        for(int j=0;j<border.Length;j++)
        {
            var p=border[j];
            var q=border[(j+1)%border.Length];
            var b=shield.Lerp(p,.91f);
            var c=shield.Lerp(q,.91f);
            Quad(p,q,c,b,Gold,hold*(.23f+.09f*Sin(j*2.4f)));
            Line(p,q,OldGold,4.2f,hold);
            Line(b,c,LightGold,1.5f,.76f*hold);
            var lift=Sat(1-Abs((u*.52f+t*.72f)*10-j)*.97f);
            if(lift>.01f)Line(p,q,LightGold,2.2f,lift*hold);
            if(j==0 || j==1 || j==5 || j==9)
            {
                var m=p.Lerp(shield,.235f);
                Quad(p,p.Lerp(q,.093f),m,p.Lerp(border[(j+9)%10],.093f),Solar,.56f*hold);
                Star(p,Gold,14*hold,hold*.87f);
            }
        }
        ink.DrawColoredPolygon([border[9],border[0],sun,border[7]],Alpha(LightGold,.09f*hold));
        ink.DrawColoredPolygon([sun,border[2],border[4],border[5]],Alpha(Solar,.13f*hold));

        // Eight rays around the sun boss echo the paladin's own shield.
        Vector2 Ray(float angle,float r)=>sun+(side*(Cos(angle)*.74f)+vertical*Sin(angle))*r;
        for(int i=0;i<8;i++)
        {
            float angle=i*PI/4;
            var tip=i==2||i==6?shield.Lerp(border[i==2?5:0],.82f):Ray(angle,i%2==0?66:47);
            var basePoint=Ray(angle,23);
            var left=Ray(angle-.31f,26);
            var right=Ray(angle+.31f,26);
            Quad(left,tip,right,basePoint,Solar,hold*.68f);
            Line(basePoint,tip,LightGold,1.65f,hold*.8f);
        }
        var circle=new Vector2[41];
        for(int j=0;j<=40;j++)circle[j]=Ray(Tau*j/40,24);
        ink.DrawPolyline(circle,Alpha(LightGold,hold*.95f),3,true);
        ink.DrawColoredPolygon(circle[..40],Alpha(Gold,hold*.29f));
        for(int i=0;i<3;i++)
        {
            float f=Sat((u*.72f+t*.76f)-i*.14f);
            if(f<.01f||f>=1)continue;
            var arc=new Vector2[23];
            for(int j=0;j<=22;j++)
            {
                float angle=j*PI/11;
                arc[j]=sun+(d*Cos(angle)*.5f+vertical*Sin(angle))*(19+f*117);
            }
            ink.DrawPolyline(arc,Alpha(LightGold,hold*.53f*Sin(f*PI)),2.1f,true);
        }
        float snap=Sin(PI*Sat((u-.06f)*1.52f));
        Flare(sun,-d,198*(1-kick),5,LightGold,a*.83f);
        Star(sun,Gold,(20+68*snap)*hold,hold*.93f,d.Angle());
        if(u>.2f && t<.36f)
        {
            float f=Sat((u-.2f)*.73f+t*1.26f);
            for(int i=0;i<14;i++)
            {
                var v=d.Rotated(Sin(i*15.21f)*1.36f);
                var p=sun+v*((74+41*Cos(i*3.7f))*f);
                Flare(p,v,29*(1-f),2.8f,LightGold,1-f);
            }
        }
        if(flight>0)
        {
            var p=sun.Lerp(target,flight*flight);
            float len=Min(570,p.DistanceTo(sun))*a;
            float size=26+23*force;
            Flare(p,d,len,size,Gold,a*.51f);
            Flare(p,d,len,6+8*force,White,a);
            for(int i=-1;i<=1;i+=2)
            {
                var q=p+n*size*1.2f*i;
                Flare(q-d*len*.17f,d,len*.57f,4,Gold,a);
                if(len>5)
                {
                    var wing=p-d*len*.32f+n*size*i;
                    Quad(p,wing,p-d*len*.71f+n*size*.68f*i,p-d*len*.3f,Gold,a*.54f);
                    Line(p,wing,LightGold,2.5f,a);
                }
            }
            Star(p,Gold,(56+force*43)*a,a,d.Angle());
        }
        if(t>0)Burst(target,Gold,t,147+146*force,21,d.X);
    }

    void Ward(float t)
    {
        float lockIn=Ease(t*3.6f), turn=1-lockIn;
        float a=Sat(t*12)*(1-Ease((t-.5f)*2))*(1-.57f*Ease((t-.32f)*4));
        if(a<=.01f)return;
        var center=source+new Vector2(85+beat*54,-18+turn*139);
        float radius=(112+17*beat)*(.46f+.54f*lockIn);
        float phase=turn*1.45f*(beat==1?-1:1);
        Vector2 Rune(float angle,float r) => center+new Vector2(.355f*Cos(angle),Sin(angle)).Rotated(.13f)*(r*radius);
        var ring=new Vector2[57];
        for(int j=0;j<57;j++)ring[j]=Rune(Tau*j/56,1);
        ink.DrawColoredPolygon(ring[..56],Alpha(Sapphire,.16f*a));
        Glow(ring,beat==1?Ice:Azure,2.8f,a);
        for(int i=0;i<6;i++)
        {
            float theta=phase+i*PI/3;
            Line(Rune(theta,.85f),Rune(theta+2*PI/3,.85f),Ice,1.8f,.92f*a);
            Sweep(center,radius*.31f,radius*.87f,.13f,theta,.86f,3.4f,Aqua,a);
            var p=Rune(theta,1);
            Star(p,Ice,18*a,a,theta);
            for(int j=1;j<=3;j++)
            {
                float v=theta+j*PI/12;
                Line(Rune(v,.92f),Rune(v,1.03f),Aqua,2,a);
            }
        }
        float flash=Sat(1-Abs(t-.28f)*6);
        Star(center,Aqua,102*flash,flash,1.7f);
        if(beat==2)
            for(int i=0;i<9;i++)
            {
                float f=Sat((t-.21f)*2.2f);
                var v=V(i*2.4f);
                var point=Rune(i*2.4f,1)+v*(f*72);
                Flare(point,v,38*(1-f),3,Ice,Sin(PI*f));
            }
    }

    static readonly Color PitchBlack=new("030206"), Soot=new("100e16"), AshEdge=new("635b70");

    void Rift(float t)
    {
        float a=Ease(t*6)*(1-Ease((t-.45f)/.55f)), r=Ease(t*5);
        if(a<.001f)return;
        var c=source;
        var axis=V(-1.16f);
        var n=Cross(axis);
        for(int i=3;i>=0;i--)
        {
            var lip=new Vector2[32];
            for(int j=0;j<32;j++)
            {
                float f=j*PI/16;
                float ripple=Sin(f*5+t*12)+.6f*Sin(f*9-t*19);
                lip[j]=c+axis*(Cos(f)*(74+7*i)*r)+n*(Sin(f)*(34+9*i+5*ripple)*a);
            }
            ink.DrawColoredPolygon(lip,Alpha(PitchBlack,(i==0?1:.33f)*a));
        }
        for(int j=0;j<5;j++)
        {
            Sweep(c,33*a+8*j,82*r+2*j,.4f,1.26f*j-4*t,3.4f,13,PitchBlack,a);
            Sweep(c,37*a+8*j,84*r+2*j,.4f,1.26f*j-4*t,1.9f,2,AshEdge,.56f*a);
        }
    }

    void Shadow(float t)
    {
        float pull=Ease((t-.58f)/.42f);
        float a=Ease(t*7)*(1-pull*pull);
        var dir=(target-source).Normalized();
        var normal=Cross(dir);
        float distance=target.DistanceTo(source);
        if(distance<10 || a<.005f)return;
        // The tail stays attached to the discard pile, then retracts into the chosen card.
        float reach=Max(0,distance-39);
        if(reach<3)return;
        float len=reach*(1-pull);
        var head=target-dir*39;
        for(int j=0;j<7;j++)
        {
            float s=j%2==0?1:-1, phase=j*2.34f;
            float span=j<3?1:.5f+.36f*Sin(phase+t*5);
            var body=new Vector2[42];
            for(int i=0;i<=20;i++)
            {
                float f=i/20f, x=f*span, arc=Sin(PI*x);
                float taper=j<3?1-f*.32f:1-f*.99f;
                float wave=Sin(x*8+t*11+phase)*13+Sin(x*16+t*8)*5;
                float width=(j==0?48:j<3?25:11)*taper*a*(.92f+.15f*Sin(f*13+phase+t*15));
                float offset=arc*(wave+(j==0?0:s*(17+6*j)))+s*15*(1-f);
                var p=head-dir*(x*len)+normal*(offset*a)+Vector2.Up*(arc*Min(len*.14f,69));
                body[i]=p+normal*width;
                body[41-i]=p-normal*width;
            }
            ink.DrawColoredPolygon(body,Alpha(j==1?Soot:PitchBlack,a*(j<3?.97f:.84f)));
            if(j>0)ink.DrawPolyline(s>0?body[..21]:body[21..],Alpha(AshEdge,.46f*a),1.5f,true);
        }
        for(int i=0;i<19;i++)
        {
            float f=(i*.618f+1-t)%1;
            float y=(i%2==0?1:-1)*(38+32*Sin(i*17+t*6));
            var p=head-dir*(f*len)+normal*(y*a)+Vector2.Up*(Sin(PI*f)*Min(len*.14f,69));
            Flare(p,dir,Min(len*f,25+21*Sin(i)),(i%4==0?9:4)*a,PitchBlack,a);
        }
    }

    void Glint(float t)
    {
        float a=1-t;
        for(int i=0;i<7;i++)
        {
            var d=V(i*Tau/7+1.2f*t);
            var p=target+d*(25+50*(1-a*a));
            Flare(p,d,22*a,5*a,PitchBlack,a);
        }
        Sweep(target,22+26*t,22+26*t,0,5*t,5,7,PitchBlack,a);
    }
}
