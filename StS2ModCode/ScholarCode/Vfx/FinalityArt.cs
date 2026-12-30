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

    internal static Pose Pull(Vector2 from, Vector2 hole, float t)
    {
        float p = Math.Clamp((t-.21f)/.79f,0,1);
        float fall = Pow(p,3.2f);
        var travel = hole-from;
        var normal = new Vector2(-travel.Y,travel.X).Normalized();
        var center = from + travel*fall + normal*(68*Sin(PI*fall)) - Vector2.Down*(32*Sin(PI*p));
        return new(center,1-.997f*Pow(p,3.55f),-.19f*p-1.1f*fall*fall,1-Ease(.9f,.999f,t));
    }

    private static ImageTexture? atlas, wind;
    internal static void Prepare()
    {
        atlas ??= global::MedievalSpire.CardEffects.Trainer.WildernessSpirits.Load("Eclipse",1536,1536);
        wind ??= global::MedievalSpire.CardEffects.Trainer.WildernessSpirits.Load("EclipseFlow",768,512);
    }

    internal static void Draw(Node2D layer, Transform2D canvas, float t, float width, Vector2 hole,
        float radius, Vector2[] origins)
    {
        void Stamp(int id, Vector2 at, float w, float h, float rotation, float alpha, float squash=1)
        {
            if (alpha<=0 || w<.1f || h<.1f) return;
            var tr = new Transform2D(rotation,at);
            if (squash != 1)
                tr = new Transform2D(-.13f,at) * new Transform2D(rotation,Vector2.Zero).Scaled(new Vector2(1,squash));
            layer.DrawSetTransformMatrix(canvas * tr);
            layer.DrawTextureRectRegion(atlas!,new Rect2(-w/2,-h/2,w,h),
                new Rect2(id%2*768,id/2*768,768,768),new Color(1,1,1,Min(1,alpha)));
        }

        layer.DrawSetTransformMatrix(canvas);
        layer.DrawRect(new Rect2(0,0,width,720),new Color(.027f,.012f,.106f,.54f*Ease(0,.45f,t)*Ease(1.28f,1.04f,t)));
        float spin = t*1.82f+t*t*1.86f;
        float size = radius*Ease(.055f,.41f,t)*Ease(1.088f,.943f,t)*(1+.13f*Ease(.47f,.95f,t));
        float light = Ease(.05f,.31f,t)*Ease(1.085f,.95f,t)*(.21f+.79f*Ease(.99f,.76f,t));
        float cloud = size*(1-.42f*Ease(.49f,.91f,t));
        Stamp(0,hole,cloud*6.94f,cloud*6.94f,spin*.72f,light,.49f);
        Stamp(1,hole,cloud*6.15f,cloud*6.15f,spin,light*.91f,.51f);

        void Gust(int row, Vector2 at, float w, float h, float a, float opacity)
        {
            if (opacity < .005f || w < 1) return;
            layer.DrawSetTransformMatrix(canvas * new Transform2D(a,at));
            layer.DrawTextureRectRegion(wind!,new Rect2(-w/2,-h/2,w,h),
                new Rect2(0,row*256,768,256),new Color(1,1,1,opacity));
        }

        // Incoming currents begin at all four edges, including the caster's side.
        float suction = Ease(.08f,.55f,t)*Ease(1.085f,.955f,t);
        if (suction>0) for (int i=0;i<76;i++)
        {
            int side = i%4;
            float f = i*.56984029f%1;
            var start = new Vector2(side==0 ? -44 : side==1 ? width+44 : f*width,
                side==2 ? -38 : side==3 ? 758 : f*720);
            var delta = start-hole;
            float distance = delta.Length();
            float p = (i*.381966f+i*i*.01731f+t*(.7f+.46f*t)*(1.05f+i%7*.084f))%1;
            float u = p*(.63f+.37f*p);
            float rot = delta.Angle()+.22f*u*u, d = distance*(1-u);
            var pos = hole+Vector2.FromAngle(rot)*d;
            float angle = rot-.44f*u*(1-u);
            float fade = Ease(0,.14f,p)*Ease(.97f,.64f,p)*suction*Ease(60,155,d);
            float len = (.17f+.19f*u)*distance;
            Gust(i%3==0 ? 1 : 0,pos,len,17+i%5*6,angle,fade*(.19f+(i%3)*.047f));
            Stamp(3,pos-Vector2.FromAngle(angle)*(len*.24f),len*.72f,6+i%4*3,angle,fade*.40f);
        }

        float flowTime = t+.12f*Max(0,t-.43f);
        float rush = Ease(.16f,.54f,t)*Ease(1.04f,.91f,t);
        if (rush>0) for (int i=0;i<16;i++)
        {
            float p = (i*.618f+flowTime*(1.08f+i%4*.17f))%1;
            float a = i*2.4f+spin*.63f+p*1.45f;
            float r = radius*(3.35f-2.62f*p)*(1-.45f*Ease(.77f,1.04f,t));
            Gust(0,hole+new Vector2(Cos(a)*r,Sin(a)*r*.57f),1.24f*r,r*.47f,
                Atan2(.57f*Cos(a),-Sin(a))+.26f,rush*Sin(PI*p)*.58f);
        }

        // Converging dust follows each victim's current center until the rim swallows it.
        float k = Ease(.13f,.39f,t)*Ease(.99f,.78f,t);
        if (k>0) foreach (var origin in origins)
        {
            var pos = Pull(origin,hole,t).Center;
            var delta = pos-hole;
            float a = delta.Angle(), d = delta.Length();
            var normal = new Vector2(-Sin(a),Cos(a));
            for(int i=0;i<5;i++)
            {
                float p = (i*.618f+flowTime*(1.68f+.16f*i))%1;
                float side = i%2==0 ? -1 : 1;
                var at = pos-delta*(p*.84f)+normal*(side*(28+i*13)*Sin(p*PI));
                Gust(1,at,d*(.42f+.39f*p),78+37*Sin(7*p+i),
                    a-side*.44f*Cos(p*PI),k*Sin(PI*p)*.71f);
            }
            Stamp(3,pos,d*.91f,56,a,k*.69f);
            Stamp(3,(hole+pos)*.5f,d*1.8f,150,a,k*.46f);
            for(int i=0;i<31;i++)
            {
                float p = (i*.618f+t*(.95f+i%5*.14f))%1, f = p*p;
                float arc = Sin(PI*p);
                float offset = arc*(22+9*(i%7))+(1-f)*Sin(i*31)*82;
                Stamp(3,pos-delta*f+normal*offset,12+116*f,i%4!=0?12:27,a+.37f*arc,k*arc*.91f);
            }
        }
        if (light>0) for(int i=0;i<88;i++)
        {
            float p = (i*.618f+t*(.46f+i%7*.055f))%1;
            float r = radius*(.71f+3.26f*Pow(1-p,1.6f)), a = i*23+spin*.58f+p*1.74f;
            Stamp(3,hole+new Vector2(Cos(a)*r,Sin(a)*r*.56f),r*.21f,i%4!=0?12:35,a+2.35f,light*Sin(PI*p)*.72f);
        }
        Stamp(1,hole,3.63f*size,3.63f*size,spin*1.32f,light,.93f);
        Stamp(2,hole,3.07f*size,3.07f*size,spin*1.57f,Ease(.04f,.14f,t));
        float flash = Ease(.975f,1.064f,t)*Ease(1.24f,1.065f,t)+Ease(0,.068f,t)*Ease(.19f,.068f,t)*.58f;
        Stamp(3,hole,1135*flash,335*flash,0,flash);
        Stamp(3,hole,302*flash,528*flash,0,flash);
        if(t>1.025f) for(int i=0;i<31;i++)
        {
            float p = Ease(1.025f,1.31f,t), a = i*2.4f;
            Stamp(3,hole+Vector2.FromAngle(a)*((75+i%7*25)*p),54*(1-p),18,a,flash*Ease(1.025f,1.06f,t));
        }
    }
}
