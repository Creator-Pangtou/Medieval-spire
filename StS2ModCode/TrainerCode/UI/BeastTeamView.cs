using System;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using TrainerMod.Content;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Relics;
using TrainerMod.Localization;

namespace TrainerMod.UI;

[HarmonyPatch(typeof(NGlobalUi), nameof(NGlobalUi.Initialize))]
internal static class BeastTeamView
{
    private static string Text(string key) =>
        new LocString("cards",TrainerStrings.Prefix+"TEAM."+key).GetRawText();

    private static void Postfix(NGlobalUi __instance, RunState runState)
    {
        var player = LocalContext.GetMe(runState);
        if (player?.Character is not Trainer || __instance.TopBar?.Map is not { } map ||
            map.GetParent() is not Control parent || parent.HasNode("TrainerTeamButton")) return;
        var icon = GD.Load<Texture2D>(BoneWhistle.BeastIcon);
        if (icon == null) return;
        var button = new TextureButton {
            Name = "TrainerTeamButton", TextureNormal = icon, IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            // Suppress the faint matte in the source texture while keeping antialiased edges.
            Material = new ShaderMaterial { Shader = new Shader { Code = """
                shader_type canvas_item;
                void fragment() {
                    COLOR.a *= smoothstep(0.12, 0.25, COLOR.a);
                }
                """ } },
            FocusMode = Control.FocusModeEnum.None, Modulate = Colors.White
        };
        parent.AddChild(button);
        if (parent is BoxContainer)
        {
            button.CustomMinimumSize = new Vector2(64,64);
            parent.MoveChild(button,map.GetIndex()+1);
        }
        else
        {
            button.AnchorLeft = button.AnchorRight = map.AnchorLeft;
            button.AnchorTop = map.AnchorTop;
            button.AnchorBottom = map.AnchorBottom;
            button.OffsetTop = map.OffsetTop;
            button.OffsetBottom = map.OffsetBottom;
            button.OffsetRight = map.OffsetLeft - 12;
            button.OffsetLeft = button.OffsetRight - Math.Max(64,map.Size.X);
        }
        button.MouseEntered += () => {
            button.Modulate = new Color(1.22f,1.22f,1.22f);
            var tip = NHoverTipSet.CreateAndShow(button, new HoverTip(
                new LocString("cards",TrainerStrings.Prefix+"TEAM.view"), Text("tooltip")));
            tip?.SetGlobalPosition(button.GlobalPosition + new Vector2(button.Size.X - tip.Size.X, button.Size.Y + 20f));
        };
        void ClearTip()
        {
            button.Modulate = Colors.White;
            NHoverTipSet.Remove(button);
        }
        button.MouseExited += ClearTip;
        button.Pressed += () => {
            ClearTip();
            if (player.Relics.OfType<BoneWhistle>().FirstOrDefault() is { } whistle)
                Show(__instance, whistle);
        };
    }

    private static StyleBoxFlat Frame(string fill, string line)
    {
        var style = new StyleBoxFlat { BgColor=new Color(fill), BorderColor=new Color(line) };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(18);
        return style;
    }

    private static void Caption(Control parent, string text, float y, int size, string color, Font? font)
    {
        var label = new Label {
            Text=text, Position=new Vector2(0,y), Size=new Vector2(parent.Size.X,size+14),
            HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=Control.MouseFilterEnum.Ignore
        };
        if (font != null) label.AddThemeFontOverride("font",font);
        label.AddThemeFontSizeOverride("font_size",size);
        label.AddThemeColorOverride("font_color",new Color(color));
        parent.AddChild(label);
    }

    private static void Show(NGlobalUi ui, BoneWhistle whistle)
    {
        if (ui.HasNode("TrainerTeamView")) return;
        var entries = whistle.InspectTeam().ToArray();
        var shade = new ColorRect {
            Name="TrainerTeamView", Color=new Color("080e16cf"), ZIndex=200,
            MouseFilter=Control.MouseFilterEnum.Stop
        };
        ui.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        void Close() { shade.Hide(); shade.QueueFree(); }
        shade.GuiInput += input => {
            if (input is InputEventMouseButton { Pressed:true, ButtonIndex:MouseButton.Left or MouseButton.Right })
            {
                shade.AcceptEvent();
                Close();
            }
        };
        try
        {
            var font=FontManager.GetSubstituteFont(LocManager.Instance.Language,FontType.Regular);
            float width=Math.Max(640,entries.Length*364+36);
            var board=new Panel { Size=new Vector2(width,696), MouseFilter=Control.MouseFilterEnum.Stop };
            board.AddThemeStyleboxOverride("panel",Frame("15232bff","997a4c"));
            shade.AddChild(board);
            void Center()
            {
                var area=shade.GetViewportRect().Size;
                float scale=Math.Min(1f,Math.Min((area.X-48)/width,(area.Y-48)/board.Size.Y));
                board.Scale=Vector2.One*scale;
                board.Position=(area-board.Size*scale)*.5f;
            }
            shade.Resized += Center;
            Center();
            Caption(board,Text("view"),17,34,"ffe0a2",font);
            Caption(board,Text("inspect"),638,20,"b4c8cd",font);
            var close = new Button {
                Text="×", TooltipText=Text("close"), Position=new Vector2(width-66,15), Size=new Vector2(48,48),
                MouseDefaultCursorShape=Control.CursorShape.PointingHand,
                Shortcut=new Shortcut { Events=[new InputEventKey { Keycode=Key.Escape }] }
            };
            close.AddThemeFontSizeOverride("font_size",28);
            close.Pressed += Close;
            board.AddChild(close);
            for (int i=0;i<entries.Length;i++)
            {
                var (choice,rank)=entries[i];
                AddMember(board,choice,rank,whistle.Enhanced,BoneWhistle.PermanentHpBonus(whistle.Owner,choice),(width-364*entries.Length)*.5f+i*364+8,font);
            }
        }
        catch (Exception e)
        {
            Close();
            Log.Warn($"[TrainerMod] Team view failed: {e}",2);
        }
    }

    private static void AddMember(Control board, BeastChoice choice, int rank, bool enhanced, int bonusHp, float x, Font? font)
    {
        var panel = new Panel {
            Position=new Vector2(x,82), Size=new Vector2(348,540), ClipContents=true,
            MouseFilter=Control.MouseFilterEnum.Ignore
        };
        panel.AddThemeStyleboxOverride("panel",Frame(rank==0?"1a252c":"21343e",rank==0?"48575e":"766448"));
        board.AddChild(panel);
        var stage = new Node2D { Position=new Vector2(174,213), Scale=Vector2.One*.84f };
        panel.AddChild(stage);
        try { BeastRecruitment.AddIdle(stage,choice); }
        catch (Exception e) { Log.Warn($"[TrainerMod] Idle preview failed: {e}",2); }
        Caption(panel,Text(rank==0?"reserve":$"rank{rank}.title"),8,26,rank==0?"a4b3bd":"ffd37c",font);
        if(rank!=0) Caption(panel,Text($"rank{rank}{(enhanced ? ".enhanced" : "")}.bonus"),46,19,"a4e6dc",font);
        string key=BeastRecruitment.Key(choice);
        Caption(panel,new LocString("cards",key+".title").GetRawText(),294,30,"ffe6bd",font);
        var description=new RichTextLabel {
            Position=new Vector2(19,346), Size=new Vector2(310,180), BbcodeEnabled=true,
            AutowrapMode=TextServer.AutowrapMode.WordSmart, ScrollActive=true,
            Text=BeastRecruitment.Description(choice, bonusHp)
                .Replace("[gold]","[color=#ffda7b]").Replace("[/gold]","[/color]")
        };
        if (font!=null) description.AddThemeFontOverride("normal_font",font);
        description.AddThemeFontSizeOverride("normal_font_size",20);
        description.AddThemeColorOverride("default_color",new Color("eef4ef"));
        description.AddThemeConstantOverride("line_separation",4);
        panel.AddChild(description);
    }
}
