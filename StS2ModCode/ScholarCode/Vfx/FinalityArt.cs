using System;
using Godot;
using static System.MathF;

namespace StS2Mod.ScholarCode.Vfx;

// Coordinates use a 720-high canvas. The preview and the combat renderer share this timeline.
internal static class FinalityArt
{
    internal const float Normal = 1.85f, Fast = 1.05f, End = 1.28f;
    internal readonly record struct Pose(Vector2 Center, float Scale, float Angle, float Alpha);

    private static float Ease(float a, float b, float t)
    {
        float x = Math.Clamp((t-a)/(b-a), 0, 1);
        return x*x*(3-2*x);
    }

    private static Vector2 Polar(float angle, float length)
        => new(Cos(angle)*length, Sin(angle)*length);

    internal static Pose Pull(Vector2 from, Vector2 hole, float t)
    {
        float x = Math.Clamp((t-.26f)/.74f, 0, 1);
        float fall = Pow(x,4.4f);
        float curve = Sin(PI*fall);
        Vector2 travel = hole-from;
        Vector2 normal = new Vector2(-travel.Y, travel.X).Normalized();
        Vector2 center = from + travel*fall + normal*(curve*62)
            - Vector2.Down*(Sin(PI*x)*27);
        return new(center, 1-.994f*Pow(x,4), -.16f*x-.78f*fall*fall, 1-Ease(.90f,1,t));
    }

    internal static void Draw(float t, float width, Vector2 hole, float radius, Vector2[] origins,
        Action<Vector2,float,Color> disk, Action<Vector2[],Color> polygon)
    {
        float light = Ease(0,.18f,t)*(1-Ease(1.03f,End,t));
        if (light <= 0) return;
        float collapse = Ease(.84f,1.04f,t);
        float open = Ease(.01f,.30f,t);
        float r = radius * open * (1-collapse) * (1+.055f*Sin(9*t)+.09f*Ease(.67f,.93f,t));
        float spin = -t*1.45f-t*t*2.7f;
        Color Ink(float red,float green,float blue,float a) => new(red,green,blue,light*a);
        polygon([new(-5,-5), new(width+5,-5),new(width+5,725),new(-5,725)],Ink(.024f,.014f,.068f,.53f));

        // Tapered arcs with angular tips, like the broken violet halo in the portrait.
        void Arc(float start,float length,float distance,float drift,float thickness,float squash,Color color)
        {
            const int n=14;
            var path=new Vector2[2*n];
            for (int j=0;j<=n;j++)
            {
                float q=(float)j/n;
                var dir=Polar(start+length*q,1);
                dir.Y*=squash;
                float d=distance+drift*q;
                path[j]=hole+dir*d;
                if(j>0 && j<n)
                    path[2*n-j]=hole+dir*(d+thickness*Sin(PI*q)*(.45f+q));
            }
            polygon(path,color);
        }

        float pulse=Ease(.96f,1.025f,t)*(1-Ease(1.025f,1.24f,t));
        if (r>1)
        {
            for (int i=16;i>=1;i--)
                disk(hole,r*(1+i*.084f),Ink(.38f,.10f,.78f,.046f));
            for (int i=0;i<17;i++)
            {
                float u=i/17f, d=r*(1.36f+u*1.47f);
                float a=i*2.4f+spin*(1-.6f*u);
                Arc(a,1.66f,d,-r*.56f,r*(i%3==0?.19f:.087f),.72f,
                    i%4==0?Ink(.46f,.37f,.68f,.44f):Ink(.027f,.016f,.083f,.74f));
                Arc(a+.1f,1.36f,d+3,-r*.51f,2.2f,.72f,Ink(.65f,.5f,.97f,.38f));
            }
            float intake=Ease(.14f,.4f,t)*(1-Ease(.87f,.985f,t));
            foreach (var from in origins)
            {
                if (intake<=0) break;
                var pose=Pull(from,hole,t);
                var v=pose.Center-hole;
                if (v.LengthSquared() < 1) continue;
                var side=new Vector2(-v.Y,v.X).Normalized();
                // Three fine streams split around the silhouette and converge at the horizon.
                for(int j=-1;j<=1;j++)
                {
                    float w=j==0?5:2;
                    var mid=hole+v*.58f+side*(j*35+Sin(15*t)*8);
                    polygon([hole,mid+side*w,pose.Center,mid-side*w],Ink(.63f,.29f,1,.57f*intake));
                }
                for (int i=0;i<27;i++)
                {
                    float p=(i*.618034f+t*(.74f+.09f*(i%5)))%1;
                    var pos=from+(hole-from)*(p*p)+side*(Sin(i*31.4f+i)*82*(1-p)+54*Sin(p*PI));
                    var dir=(hole-from).Normalized();
                    float w=1+i%4;
                    polygon([pos+dir*w*4,pos+side*w,pos-dir*w*2,pos-side*w],
                        Ink(.86f,.72f,1,intake*Sin(PI*p)));
                }
            }
            for (int i=0;i<90;i++)
            {
                float u=(i*.754878f+t*(.38f+.05f*(i%6)))%1;
                float a=i*2.4f+spin*.66f-u*2;
                float d=r*(1+2.65f*(1-u)*(1-u));
                var pos=hole+Polar(a,d);
                var axis=Polar(a+1.08f,1);
                float w=(.8f+i%5)*Math.Min(1,r/40);
                polygon([pos-axis*w*3,pos+Polar(a,w),pos+axis*w*1.5f,pos-Polar(a,w*.65f)],
                    i%4==0?Ink(.87f,.74f,1,Sin(PI*u)):Ink(.06f,.026f,.13f,.93f*Sin(PI*u)));
            }
            disk(hole,r*1.22f,Ink(.19f,.036f,.37f,.93f));
            for(int i=0;i<12;i++)
            {
                float a=i*Tau/12+spin+.17f*Sin(i*12.97f);
                Arc(a,.93f,r*(1.08f+.068f*Sin(i*7.22f+t*9)),-r*.15f,r*(.19f+.083f*Sin(i*13.9f)),1,
                    i%3==1?Ink(.76f,.44f,1,.96f):Ink(.5f,.15f,.94f,.97f));
            }
            for(int i=9;i>0;i--)disk(hole,r*(1+i*.021f),Ink(.89f,.62f,1,.084f));
            disk(hole,r*1.052f,Ink(1,.96f,1,1));
            disk(hole,r,Ink(.003f,.001f,.009f,1));
            for(int i=0;i<9;i++)
                Arc(i*Tau/9+spin*1.4f,.71f,r*1.02f,-r*.078f,r*.062f,1,Ink(1,.98f,1,.98f));
        }
        if(pulse>0)
        {
            for(int i=24;i>0;i--)disk(hole,i*radius*.058f*pulse,Ink(.74f,.39f,1,.06f*pulse));
            float wave=Ease(1,1.25f,t);
            for(int i=0;i<28;i++)
            {
                float a=i*2.4f;
                var dir=Polar(a,1);
                var p=hole+dir*(radius*(.17f+wave*(.82f+.6f*Sin(i))));
                var w=Polar(a+PI/2,1.6f*pulse);
                polygon([p-w,p+dir*radius*.23f*pulse,p+w],Ink(.9f,.81f,1,pulse));
            }
            for(int i=0;i<4;i++)
            {
                var end=Polar(i*PI/2,radius*(i%2==0?1.88f:.59f)*pulse);
                var side=Polar((i+1)*PI/2,7*pulse);
                polygon([hole+side,hole+end,hole-side],Ink(1,.94f,1,pulse));
            }
            disk(hole,10*pulse,Ink(1,1,1,pulse));
        }
    }
}
