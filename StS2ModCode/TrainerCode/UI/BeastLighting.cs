using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Localization;
using TrainerMod.Content.Cards;
using TrainerMod.Localization;

namespace TrainerMod.UI;

internal static class BeastLighting
{
    // Choice models are all tokens. The animal's recruitment tier determines its light.
    internal static int Tier(BeastChoice beast) => beast switch
    {
        VultureChoice or HawkChoice or StitchedChoice or FoxChoice => 1,
        BearChoice or LionChoice or ElephantChoice or ExperimentChoice => 2,
        _ => 0
    };

    private static Sprite2D Halo(Node parent, Color color, int width, int height, float y)
    {
        var glow = new Sprite2D {
            Position = new Vector2(0, y),
            Texture = new GradientTexture2D {
                Width = width, Height = height, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f),
                Gradient = new Gradient {
                    Offsets = [0, .48f, .78f, 1],
                    Colors = [color, new Color(color, color.A*.73f), new Color(color, color.A*.19f), new Color(color, 0)]
                }
            }
        };
        parent.AddChild(glow);
        return glow;
    }

    internal static void Add(Node2D stage, BeastChoice choice, bool flying)
    {
        int tier = Tier(choice);
        Color tint = tier switch {
            2 => new Color("ffaf32"),
            1 => new Color("49b9ff"),
            _ => new Color("d4e4f2")
        };
        var aura = Halo(stage, new Color(tint, tier == 0 ? .36f : .8f), 370, 334, flying ? -48 : -8);
        var pulse = aura.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        pulse.TweenProperty(aura, "modulate:a", .66f, 1.55);
        pulse.TweenProperty(aura, "modulate:a", 1f, 1.55);
        if (tier == 0) return;
        // Drifting motes stay behind the silhouette, away from the name and team badge.
        for (int i = 0; i < tier * 5; i++)
        {
            var star = new Polygon2D {
                Polygon = [new(0,-6),new(1,-1),new(4,0),new(1,1),new(0,6),new(-1,1),new(-4,0),new(-1,-1)],
                Color = tint.Lerp(Colors.White, .45f), Modulate = Colors.Transparent,
                Position = new Vector2((i%2==0 ? 1 : -1)*(66+i*31%78), 60-i*23%113)
            };
            stage.AddChild(star);
            float y = star.Position.Y;
            var tw = star.CreateTween().SetLoops();
            tw.TweenInterval(.15+i*.19);
            tw.TweenProperty(star, "position:y", y-100, 1.9).From(y);
            tw.Parallel().TweenProperty(star, "modulate", Colors.White, .55);
            tw.Parallel().TweenProperty(star, "modulate", Colors.Transparent, .85).From(Colors.White).SetDelay(1.05);
        }
    }

    internal static void AddTeamMark(Node2D stage, Font font)
    {
        var mark = new Node2D { Name = "TeamMark", Visible = false };
        stage.AddChild(mark);
        Halo(mark, new Color("ffbd32dd"), 310, 82, 94);
        var oval = Enumerable.Range(0, 64).Select(i => {
            float theta = i * Mathf.Tau / 64;
            return new Vector2(136*Mathf.Cos(theta), 94+21*Mathf.Sin(theta));
        }).ToArray();
        mark.AddChild(new Line2D { Points = oval, Closed = true, Width = 4, DefaultColor = new Color("ffdf69"), Antialiased = true });
        var badge = new Polygon2D { Name = "Badge",
            Position = new Vector2(0, -177), Color = new Color("ffda68"),
            Polygon = [new(-76,0),new(-58,-21),new(58,-21),new(76,0),new(58,21),new(-58,21)]
        };
        mark.AddChild(badge);
        badge.AddChild(new Line2D { Points = [new(-52,-1),new(-45,7),new(-32,-8)], Width = 5,
            DefaultColor = new Color("442815"), Antialiased = true });
        var label = new Label {
            Name = "Rank",
            Position = new Vector2(-30,-21), Size = new Vector2(92,42),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", 24);
        label.AddThemeColorOverride("font_color", new Color("402311"));
        badge.AddChild(label);
        var bonus = new Label {
            Name="Bonus", Position=new Vector2(-139,163), Size=new Vector2(278,36),
            HorizontalAlignment=HorizontalAlignment.Center, MouseFilter=Control.MouseFilterEnum.Ignore
        };
        bonus.AddThemeFontOverride("font",font);
        bonus.AddThemeFontSizeOverride("font_size",21);
        bonus.AddThemeColorOverride("font_color",new Color("ffdf86"));
        bonus.AddThemeConstantOverride("outline_size",6);
        mark.AddChild(bonus);
    }

    internal static Button SwapButton()
    {
        var button = new Button {
            Size=new Vector2(60,50), PivotOffset=new Vector2(30,25),
            MouseFilter=Control.MouseFilterEnum.Stop, MouseDefaultCursorShape=Control.CursorShape.PointingHand,
            FocusMode=Control.FocusModeEnum.None, ZIndex=12,
            TooltipText=new LocString("cards",TrainerStrings.Prefix+"TEAM.swap").GetRawText()
        };
        foreach(var state in new[]{"normal","hover","pressed"})
        {
            var box = new StyleBoxFlat {
                BgColor = new Color(state=="hover"?"3e423a":"192429"),
                BorderColor = new Color(state=="normal"?"b48d4c":"ffe7a1")
            };
            box.SetBorderWidthAll(2);
            box.SetCornerRadiusAll(14);
            button.AddThemeStyleboxOverride(state,box);
        }
        // 两支相反的箭头共用一个点击区，不依赖字体是否包含特殊字符。
        foreach(bool right in new[]{true,false})
            button.AddChild(new Polygon2D {
                Position=new Vector2(30,right?18:32), Rotation=right?0:Mathf.Pi,
                Color=new Color("ffdf87"),
                Polygon=[new(-17,-2.5f),new(6,-2.5f),new(6,-8),new(18,0),new(6,8),new(6,2.5f),new(-17,2.5f)]
            });
        return button;
    }
}
