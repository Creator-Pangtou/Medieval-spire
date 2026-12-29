using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using TrainerMod.Content;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Relics;
using TrainerMod.Content.Monsters;
using TrainerMod.Localization;

namespace TrainerMod.UI;

internal sealed partial class BeastCodexScreen : Control
{
    private static readonly string[] Clips = ["idle_loop", "attack", "cast", "hurt", "death", "revive"];
    private readonly Control page = new() { Size = new(1600, 900) };
    private readonly Control stage = new() { ClipContents = true };
    private readonly Godot.Timer reset = new() { OneShot = true };
    private readonly List<Button> forms = new();
    private readonly List<Button> animations = new();
    private readonly Dictionary<Entry, Button> roster = new();
    private readonly RichTextLabel description = new() { BbcodeEnabled = true, ScrollActive = true };
    private readonly Label heading = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Label traitTitle = new() { Modulate = new Color("ffda72"), MouseFilter = MouseFilterEnum.Ignore };
    private readonly TextureRect traitIcon = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
    private Entry selected = null!;
    private Node2D? sprite;
    private Font? font;
    private Control? hovering;

    private static string Text(string key) => new LocString("main_menu_ui", "COMPENDIUM_BEAST_CODEX." + key).GetRawText();
    private sealed record Entry(string Id, LocString Title, LocString Description, string[] Icons,
        float Scale, Vector2 Position);

    private static Entry Recruit(BeastChoice choice)
    {
        var (id, scale, flying) = BeastRecruitment.Art(choice);
        return new Entry(id, new LocString("cards", BeastRecruitment.Key(choice) + ".title"),
            new LocString("cards", BeastRecruitment.Key(choice) + ".description"), Powers(choice),
            scale * (id == "bear" ? 1.45f : 1.8f), new Vector2(520, flying ? 274 : 337));
    }

    // Codex-only forms share the combat list, never the recruitment bits or the saved roster.
    private static Entry Ancient(AncientForm form)
    {
        string key = TrainerStrings.Prefix + form.Id.ToUpperInvariant();
        var (scale, position) = AncientPreview(form.Id, false);
        return new Entry(form.Id, new LocString("monsters", key + "_MODEL.name"),
            new LocString("cards", key + "_ANCIENT.description"),
            [form.Id + "_power"], scale, position);
    }

    // Frame the foot rather than the whole leg. Allow room for the flyer's death dive.
    internal static (float Scale, Vector2 Position) AncientPreview(string id, bool death) => id switch
    {
        "allosaurus" => (.31f, new Vector2(475, 337)),
        "pteranodon" when death => (.14f, new Vector2(520, 174)),
        "pteranodon" => (.20f, new Vector2(520, 251)),
        "diplodocus" => (.42f, new Vector2(520, 340)),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static string[] Powers(BeastChoice choice) => choice is ExperimentChoice
        ? ["experiment_command_power", "two_heads_power", "three_heads_power"]
        : [BeastRecruitment.Art(choice).Id + "_command_power"];
    internal static Texture2D TraitIcon(BeastChoice choice) => Icon(Powers(choice)[0]);
    private static Texture2D Icon(string power) =>
        GD.Load<Texture2D>(Trainer.ResourceRoot + "/images/powers/big/" + power + ".png");

    internal static IEnumerable<IHoverTip> Traits(BeastChoice choice) => EntryTips(Recruit(choice));

    private static IEnumerable<IHoverTip> EntryTips(Entry entry)
    {
        yield return new HoverTip(entry.Title, entry.Description, Icon(entry.Icons[0]));
        foreach (string power in entry.Icons.Skip(1))
        {
            string key = TrainerStrings.Prefix + power.ToUpperInvariant();
            yield return new HoverTip(new LocString("powers", key + ".title"),
                new LocString("powers", key + ".description"), Icon(power));
        }
    }

    private void Place(Control node, float x, float y, float w, float h, int size = 24)
    {
        page.AddChild(node);
        node.Position = new(x, y);
        node.Size = new(w, h);
        if (font != null) node.AddThemeFontOverride("font", font);
        node.AddThemeFontSizeOverride("font_size", size);
    }

    private Button MakeButton(string text, Action click, int size = 22)
    {
        var button = new Button { Text = text, MouseDefaultCursorShape = CursorShape.PointingHand,
            ClipText = true, IconAlignment = HorizontalAlignment.Left, ExpandIcon = true };
        button.AddThemeConstantOverride("icon_max_width", 44);
        button.AddThemeFontSizeOverride("font_size", size);
        if (font != null) button.AddThemeFontOverride("font", font);
        button.AddThemeColorOverride("font_pressed_color", new Color("ffdf88"));
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var box = new StyleBoxFlat { BgColor = new Color(state == "normal" ? "18262b" : "35443e"),
                BorderColor = new Color(state == "normal" ? "465451" : "d8ae65"), ContentMarginLeft = 12, ContentMarginRight = 12 };
            box.SetBorderWidthAll(2);
            box.SetCornerRadiusAll(7);
            button.AddThemeStyleboxOverride(state, box);
        }
        button.Pressed += click;
        return button;
    }

    private void HideTips()
    {
        if (hovering != null && IsInstanceValid(hovering)) NHoverTipSet.Remove(hovering);
        hovering = null;
    }

    private void AttachTips(Button button, Func<Entry> choice)
    {
        void Show()
        {
            HideTips();
            hovering = button;
            NHoverTipSet.CreateAndShow(button, EntryTips(choice()).ToList(), HoverTipAlignment.Left);
        }
        void Clear() { if (hovering == button) HideTips(); }
        button.MouseEntered += Show;
        button.MouseExited += Clear;
        button.FocusEntered += Show;
        button.FocusExited += Clear;
    }

    public override void _Ready()
    {
        Name = "BeastCodexScreen";
        ZIndex = 100;
        MouseFilter = MouseFilterEnum.Stop;
        font = FontManager.GetSubstituteFont(LocManager.Instance.Language, FontType.Regular);
        var background = new ColorRect { Color = new Color("0c151a") };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(page);
        void Layout()
        {
            Size = GetViewportRect().Size;
            page.Scale = Vector2.One * Mathf.Min(Size.X / 1600, Size.Y / 900);
            page.Position = (Size - page.Size * page.Scale) / 2;
        }
        Layout();
        GetViewport().SizeChanged += Layout;
        TreeExiting += () => { GetViewport().SizeChanged -= Layout; HideTips(); };
        AddChild(reset);
        reset.Timeout += () => Play(0);

        Place(new Label { Text = Text("title"), Modulate = new Color("efd098") }, 1160, 30, 390, 60, 34);
        Place(heading, 60, 25, 1040, 64, 42);
        heading.Modulate = new Color("ffda8c");
        Place(stage, 60, 100, 1040, 380);
        Place(new ColorRect { Color = new Color("967d50") }, 130, 480, 900, 2);
        for (int i = 0; i < Clips.Length; i++)
        {
            int clip = i;
            var button = MakeButton(Text(Clips[i]), () => Play(clip), 19);
            button.ToggleMode = true;
            animations.Add(button);
            Place(button, 60 + 175 * i, 500, 164, 54);
        }
        var panel = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        var frame = new StyleBoxFlat { BgColor = new Color("1b282e"), BorderColor = new Color("49636d") };
        frame.SetBorderWidthAll(4);
        frame.SetCornerRadiusAll(6);
        panel.AddThemeStyleboxOverride("panel", frame);
        Place(panel, 60, 570, 1040, 237);
        Place(traitTitle, 83, 580, 0, 42, 25);
        Place(traitIcon, 0, 581, 40, 40);
        traitTitle.Resized += () => traitIcon.Position = new Vector2(traitTitle.Position.X + traitTitle.Size.X + 8, 581);
        for (int i = 0; i < 3; i++)
        {
            int form = i;
            var button = MakeButton("", () => SelectForm(form), 18);
            button.ToggleMode = true;
            AttachTips(button, () => selected);
            forms.Add(button);
            Place(button, 409 + 227 * i, 579, 217, 45);
        }
        Place(description, 83, 631, 994, 164);
        if (font != null) description.AddThemeFontOverride("normal_font", font);
        description.AddThemeFontSizeOverride("normal_font_size", 22);
        description.AddThemeConstantOverride("line_separation", 5);
        Place(MakeButton("‹  " + Text("back"), QueueFree), 66, 820, 230, 56);

        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        Place(scroll, 1150, 100, 400, 766);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);
        // Use the recruitment pools without changing the saved roster order.
        var choices = BoneWhistle.Choices.OrderBy(c =>
            (BoneWhistle.TierMask(1) & c.Bit) != 0 ? 1 :
            (BoneWhistle.TierMask(4) & c.Bit) != 0 ? 2 :
            (BoneWhistle.TierMask(7) & c.Bit) != 0 ? 3 : 0).Select(Recruit).ToList();
        void AddEntry(Entry choice)
        {
            var button = MakeButton(choice.Title.GetRawText(), () => Select(choice), 22);
            button.ToggleMode = true;
            button.Icon = Icon(choice.Icons[0]);
            button.CustomMinimumSize = new(0, 54);
            list.AddChild(button);
            roster.Add(choice, button);
            AttachTips(button, () => choice);
        }
        foreach (var choice in choices) AddEntry(choice);
        var header = new Label { Text = Text("ancient"), Modulate = new Color("ffda72"),
            HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new(0, 44) };
        if (font != null) header.AddThemeFontOverride("font", font);
        header.AddThemeFontSizeOverride("font_size", 22);
        list.AddChild(header);
        foreach (var form in AncientForm.All) AddEntry(Ancient(form));
        Select(choices[0]);
        animations[0].GrabFocus();
    }

    private void Select(Entry choice)
    {
        selected = choice;
        heading.Text = choice.Title.GetRawText();
        foreach (var (entry, button) in roster) button.SetPressedNoSignal(entry == choice);
        traitTitle.Text = choice.Title.GetRawText();
        traitTitle.ResetSize();
        traitIcon.Texture = Icon(choice.Icons[0]);
        description.Text = choice.Description.GetRawText().Replace("[gold]", "[color=#ffdb88]").Replace("[/gold]", "[/color]");
        description.ScrollToLine(0);
        string[] powers = choice.Icons;
        for (int i = 0; i < forms.Count; i++)
        {
            forms[i].Visible = powers.Length > 1 && i < powers.Length;
            if (!forms[i].Visible) continue;
            forms[i].Icon = Icon(powers[i]);
            forms[i].Text = new LocString("powers", TrainerStrings.Prefix + powers[i].ToUpperInvariant() + ".title").GetRawText();
        }
        SelectForm(0);
    }

    private void SelectForm(int form)
    {
        reset.Stop();
        if (sprite != null) { stage.RemoveChild(sprite); sprite.QueueFree(); }
        for (int i = 0; i < forms.Count; i++) forms[i].SetPressedNoSignal(i == form);
        var id = selected.Id;
        if (form > 0) id += "_" + (form + 1);
        animations[5].Visible = form > 0;
        sprite = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
        stage.AddChild(sprite);
        sprite.Call("set_skeleton_data_res", CombatVisuals.Skeleton(id));
        sprite.Scale = Vector2.One * selected.Scale;
        sprite.Position = selected.Position;
        Play(0);
    }

    private void Play(int index)
    {
        reset.Stop();
        if (selected.Id == "pteranodon" && sprite != null)
        {
            var (scale, position) = AncientPreview(selected.Id, Clips[index] == "death");
            sprite.Scale = Vector2.One * scale;
            sprite.Position = position;
        }
        var state = sprite?.Call("get_animation_state").AsGodotObject();
        var track = state?.Call("set_animation", Clips[index], index == 0, 0).AsGodotObject();
        for (int i = 0; i < animations.Count; i++) animations[i].SetPressedNoSignal(i == index);
        if (index != 0 && track != null) reset.Start(Math.Max(.1, track.Call("get_animation_end").AsDouble()));
    }

    public override void _Input(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho() || !e.IsActionPressed(MegaInput.pauseAndBack)) return;
        GetViewport().SetInputAsHandled();
        QueueFree();
    }
}
