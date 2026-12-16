using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput; // MegaInput
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers; // SceneHelper
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi; // NBackButton
using MegaCrit.Sts2.Core.Nodes.GodotExtensions; // NClickableControl
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 本局香料收藏【只读查看器】（顶栏香料包入口打开）。
/// 全局最顶模态：由入口挂到 NGlobalUi 根并 MoveChild 至最末（可盖住地图/暂停/一切弹层）；
/// 自带全屏暗幕+根 MouseFilter Stop 阻断下层输入；Esc 或"关闭"按钮退出。
/// 玩家实例 = 香囊遗物 Owner（与效果/掉落/调香同一锚点），见入口解析。
/// </summary>
public sealed partial class SpiceCollectionViewerScreen : Control
{
    private const string RestUi = "rest_site_ui";

    private readonly Player _owner;
    private readonly int _slotCount;
    private readonly SachetGrade? _grade;

    private HBoxContainer _slotRow = null!;
    private GridContainer _grid = null!;
    private ScrollContainer _scroll = null!;

    private static string Txt(string table, string key)
    {
        LocString s = new(table, key);
        return s.Exists() ? s.GetFormattedText() : key;
    }

    public SpiceCollectionViewerScreen(Player owner)
    {
        _owner = owner;
        ISachetModel? sachet = owner.Relics.OfType<ISachetModel>().FirstOrDefault();
        _slotCount = sachet?.SlotCount ?? SpiceLoadout.MaxSlots;
        _grade = sachet?.Grade;
    }

    public override void _Ready()
    {
        Name = "SpiceCollectionViewerScreen";
        //⚠️ 与药材图鉴同一口径：本屏挂在 NGlobalUi 根（可能不是全尺寸容器），
        //显式设成视口尺寸，避免 FullRect 锚点塌缩到 0×0。
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Position = Vector2.Zero;
        Size = GetViewportRect().Size;
        MouseFilter = MouseFilterEnum.Stop;

        GD.Print($"[StS2Mod] 收藏查看器打开 player={_owner.GetHashCode()} owned={SpiceLoadout.Get(_owner).Owned.Count}");

        //全屏底色（与药材图鉴一致，不画窗口/面板）。
        ColorRect background = new() { Color = new Color(0.06f, 0.055f, 0.05f, 1f) };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        background.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(background);

        MarginContainer page = new();
        page.SetAnchorsPreset(LayoutPreset.FullRect);
        page.MouseFilter = MouseFilterEnum.Ignore;
        page.AddThemeConstantOverride("margin_left", 48);
        page.AddThemeConstantOverride("margin_right", 32);
        page.AddThemeConstantOverride("margin_top", 24);
        //底部给左下角红色返回标留位。
        page.AddThemeConstantOverride("margin_bottom", 104);
        AddChild(page);

        VBoxContainer vbox = new();
        vbox.AddThemeConstantOverride("separation", 12);
        vbox.MouseFilter = MouseFilterEnum.Ignore;
        page.AddChild(vbox);

        Label title = MakeLabel(Txt(RestUi, "SPICE_VIEWER.title"), 30);
        title.HorizontalAlignment = HorizontalAlignment.Left;
        vbox.AddChild(title);

        Label equippedHeader = MakeLabel(Txt(RestUi, "SPICE_VIEWER.equipped"), 20);
        equippedHeader.Modulate = new Color(0.95f, 0.82f, 0.4f);
        vbox.AddChild(equippedHeader);

        _slotRow = new HBoxContainer();
        _slotRow.Alignment = BoxContainer.AlignmentMode.Center;
        _slotRow.AddThemeConstantOverride("separation", 14);
        _slotRow.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(_slotRow);

        Label collectionHeader = MakeLabel(Txt(RestUi, "SPICE_VIEWER.collection"), 20);
        collectionHeader.Modulate = new Color(0.95f, 0.82f, 0.4f);
        vbox.AddChild(collectionHeader);

        HBoxContainer listRow = new()
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        listRow.AddThemeConstantOverride("separation", 2);
        vbox.AddChild(listRow);

        _scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            //保持 Auto（滚轮需要内置条 is_visible）；内置条调透明，外面用原生 NScrollbar。
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            MouseFilter = MouseFilterEnum.Stop,
        };
        listRow.AddChild(_scroll);
        NativeScrollbarHelper.HideBuiltIn(_scroll);

        _grid = new GridContainer();
        _grid.Columns = 9;
        _grid.AddThemeConstantOverride("h_separation", 10);
        _grid.AddThemeConstantOverride("v_separation", 10);
        _grid.MouseFilter = MouseFilterEnum.Ignore;

        CenterContainer center = new()
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        center.AddChild(_grid);
        _scroll.AddChild(center);

        NScrollbar? nativeBar = NativeScrollbarHelper.CreateBar();
        if (nativeBar != null)
        {
            listRow.AddChild(nativeBar);
            NativeScrollbarHelper.Attach(this, _scroll, nativeBar);
        }

        AddNativeBackButton();
        Rebuild();
    }

    /// <summary>左下角游戏原生红色返回标（NBackButton）；与调香界面同款。</summary>
    private void AddNativeBackButton()
    {
        try
        {
            NBackButton back = SceneHelper.Instantiate<NBackButton>("ui/back_button");
            back.Name = "SpiceCollectionBackButton";
            AddChild(back);
            //出生为禁用并滑出屏外，必须显式启用。
            back.Enable();
            back.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => Close()));
            back.GrabFocus();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 香料收藏：返回按钮创建失败: {e.Message}");
        }
    }

    /// <summary>全局最顶模态：Esc 始终属于本屏（永远最末），吞掉并关闭。</summary>
    public override void _Input(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho())
            return;
        if (!e.IsActionPressed(MegaInput.pauseAndBack))
            return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    private void Rebuild()
    {
        foreach (Node n in _slotRow.GetChildren())
            n.QueueFree();
        foreach (Node n in _grid.GetChildren())
            n.QueueFree();

        SpiceLoadout loadout = SpiceLoadout.Get(_owner);
        List<ModelId> equipped = new();
        //按有效槽数渲染，空槽也画出来（负载里的装备表可能比有效槽数短）。
        for (int i = 0; i < _slotCount; i++)
        {
            ModelId? id = i < loadout.Equipped.Count ? loadout.Equipped[i] : null;
            if (id is { } vid)
                equipped.Add(vid);

            PanelContainer cell = new();
            cell.CustomMinimumSize = new Vector2(96, 96);
            cell.MouseFilter = MouseFilterEnum.Stop;
            cell.AddThemeStyleboxOverride("panel", CellStyle(id, borderGold: false));

            if (id is { } sid && SpiceModel.TryLoadIcon(sid) is { } tex)
            {
                CenterContainer cent = new() { MouseFilter = MouseFilterEnum.Ignore };
                cent.AddChild(MakeIcon(tex, 76f));
                cell.AddChild(cent);
                WireHover(cell, sid);
            }
            _slotRow.AddChild(cell);
        }

        foreach (ModelId id in loadout.Owned.Where(o => !equipped.Contains(o)))
        {
            PanelContainer card = new();
            card.CustomMinimumSize = new Vector2(96, 96);
            card.MouseFilter = MouseFilterEnum.Stop;
            card.AddThemeStyleboxOverride("panel", CellStyle(id, borderGold: SpiceIsBoss(id)));

            CenterContainer cent = new() { MouseFilter = MouseFilterEnum.Ignore };
            if (SpiceModel.TryLoadIcon(id) is { } tex)
                cent.AddChild(MakeIcon(tex, 76f));
            card.AddChild(cent);

            WireHover(card, id);
            _grid.AddChild(card);
        }
    }

    private static StyleBoxFlat CellStyle(ModelId? id, bool borderGold)
    {
        StyleBoxFlat sb = new()
        {
            CornerRadiusBottomLeft = 10,
            CornerRadiusBottomRight = 10,
            CornerRadiusTopLeft = 10,
            CornerRadiusTopRight = 10,
        };
        if (id == null)
        {
            sb.BgColor = new Color(0.16f, 0.16f, 0.2f, 1f);
            sb.BorderColor = new Color(0.45f, 0.45f, 0.5f, 1f);
            sb.SetBorderWidthAll(1);
        }
        else if (borderGold)
        {
            sb.BgColor = new Color(0.2f, 0.18f, 0.11f, 1f);
            sb.BorderColor = new Color(0.95f, 0.8f, 0.35f, 1f);
            sb.SetBorderWidthAll(1);
        }
        else
        {
            sb.BgColor = new Color(0.16f, 0.2f, 0.13f, 1f);
            sb.BorderColor = new Color(0.6f, 0.75f, 0.5f, 1f);
            sb.SetBorderWidthAll(1);
        }
        return sb;
    }

    private static bool SpiceIsBoss(ModelId id) =>
        ModelDb.GetByIdOrNull<SpiceModel>(id) is { IsBossSpice: true };

    private void WireHover(Control c, ModelId id)
    {
        c.MouseEntered += () =>
        {
            NHoverTipSet.Remove(c);
            SpiceModel? spice = ModelDb.GetByIdOrNull<SpiceModel>(id);
            if (spice == null)
                return;
            LocString title = new("spices", spice.TitleLocKey);
            string effect = _grade is { } grade ? spice.GetEffectText(grade) : "";
            if (effect.Length == 0)
                return;
            NHoverTipSet? tip = NHoverTipSet.CreateAndShow(c,
                new IHoverTip[] { new HoverTip(title, effect, SpiceModel.TryLoadIcon(id)) });
            tip?.SetGlobalPosition(c.GetGlobalRect().Position + new Vector2(0, c.GetGlobalRect().Size.Y + 10f));
        };
        c.MouseExited += () => NHoverTipSet.Remove(c);
    }

    private void Close()
    {
        QueueFree();
    }

    // ---- 助手（与调香弹层同款，局部私有拷贝） ----

    private static Label MakeLabel(string text, int fontSize)
    {
        Label label = new() { Text = text };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    private static TextureRect MakeIcon(Texture2D texture, float size) =>
        new()
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(size, size),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };

}
