using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer; // NetScreenType
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers; // SceneHelper
using MegaCrit.Sts2.Core.HoverTips; // IHoverTip
using MegaCrit.Sts2.Core.Localization; // LocString
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi; // NConfirmButton / NBackButton
using MegaCrit.Sts2.Core.Nodes.GodotExtensions; // NClickableControl / NButton
using MegaCrit.Sts2.Core.Nodes.HoverTips; // NHoverTipSet（游戏原生悬停面板）
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays; // NOverlayStack / IOverlayScreen
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext; // IScreenContext

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 调香弹层（纯代码构建，无 .tscn）。
/// 布局：显式按视口尺寸铺全屏 + 手动居中面板（不依赖锚点/容器尺寸——运行时控件拿不到父容器尺寸时锚点会塌缩到左上角）。
/// 交互：信号驱动手工拖拽。拖拽源 = 收藏卡 或 已装香料的槽位；释放时按全局坐标命中 槽位/收藏区。
/// 空区域（面板留白/暗幕）的鼠标事件统一漏斗到根节点判定，保证任何位置松开都收得到。
/// 生命周期照 NChooseARelicSelection：TCS + NOverlayStack.Push/Remove（Remove 由本类自己调）。
/// 仅确认时返回工作槽位，取消不消耗次数。
/// </summary>
public sealed partial class BlendTrayScreen : Control, IOverlayScreen
{
    private const string RestUi = "rest_site_ui";

    private readonly Player _owner;
    private readonly int _slotCount;
    private readonly SachetGrade? _grade; // 香囊档位（悬停效果行文用）
    private readonly ModelId?[] _slots; // 工作槽位（仅装/卸/换，不动 Owned）

    private readonly TaskCompletionSource<List<ModelId?>?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HBoxContainer _slotRow = null!;
    private GridContainer _grid = null!;
    private Control _collectionBackdrop = null!;
    private NConfirmButton _confirm = null!; // 右下确认（原版对勾）
    private NBackButton _back = null!;       // 左下返回（原版箭头，Esc 亦触发）
    private Label _messageLabel = null!; // Boss 单件限制等提示（成功后清除）
    private ScrollContainer _scroll = null!;
    private readonly List<Control> _slotCells = new();

    // ---- 拖拽状态 ----
    private bool _dragging;
    private int _dragFromSlot = -1; // >=0 = 从装备槽拖出；-1 = 从收藏拖出
    private ModelId? _dragId;
    private PanelContainer? _ghost; // 跟随鼠标的半透明香料图标（复用实例，Ignore 不挡落点判定）
    private TextureRect _ghostIcon = null!;

    private static string Txt(string table, string key)
    {
        LocString s = new(table, key);
        return s.Exists() ? s.GetFormattedText() : key;
    }

    public BlendTrayScreen(Player owner)
    {
        _owner = owner;
        ISachetModel? sachet = owner.Relics.OfType<ISachetModel>().FirstOrDefault();
        _slotCount = sachet?.SlotCount ?? SpiceLoadout.MaxSlots;
        _grade = sachet?.Grade;
        //工作槽按有效槽数（基础 + 外部加成）分配；负载里的装备表可能还没填满这些格。
        _slots = new ModelId?[Math.Max(_slotCount, SpiceLoadout.MaxSlots)];
        SpiceLoadout loadout = SpiceLoadout.Get(owner);
        for (int i = 0; i < _slots.Length && i < loadout.Equipped.Count; i++)
            _slots[i] = loadout.Equipped[i];

        GD.Print($"[StS2Mod][spice-debug] BlendTray ctor netId={owner.NetId} hash={owner.GetHashCode()} " +
                 $"owned={loadout.Owned.Count} first3=[{string.Join(",", loadout.Owned.Take(3).Select(m => m.Entry))}]");
    }

    /// <summary>等用户关闭；返回关闭瞬间的工作槽位（确认时提交，取消返回 null）。</summary>
    public Task<List<ModelId?>?> WaitClosed() => _result.Task;

    // ============ IOverlayScreen / IScreenContext ============

    public NetScreenType ScreenType => NetScreenType.Room;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _confirm;

    public void AfterOverlayOpened() { }
    public void AfterOverlayShown() => Visible = true;
    public void AfterOverlayHidden() => Visible = false;
    public void AfterOverlayClosed()
    {
        if (!_result.Task.IsCompleted)
            _result.TrySetCanceled(); // 外部清屏（地图/房间销毁）：取消等待
        QueueFree();
    }

    public override void _Ready()
    {
        Name = "BlendTrayScreen";

        // 显式铺满视口（挂在 overlay 上，避免锚点塌缩）
        Vector2 viewport = GetViewportRect().Size;
        Position = Vector2.Zero;
        Size = viewport;
        MouseFilter = MouseFilterEnum.Stop;
        WireRelease(this); // 根上释放：任何未被子节点消费的位置松开都做命中判定

        // 全屏底色（与药材图鉴/收藏查看器一致，不画窗口/面板）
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
        //底部给左下返回/右下确认留位。
        page.AddThemeConstantOverride("margin_bottom", 104);
        AddChild(page);

        VBoxContainer vbox = new();
        vbox.AddThemeConstantOverride("separation", 12);
        vbox.MouseFilter = MouseFilterEnum.Ignore;
        page.AddChild(vbox);

        // 标题
        Label title = MakeLabel(Txt(RestUi, "OPTION_BLEND.tray_title"), 30);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);

        // 提示
        Label hint = MakeLabel(Txt(RestUi, "OPTION_BLEND.tray_hint"), 15);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(hint);

        // 槽位行
        _slotRow = new HBoxContainer();
        _slotRow.Alignment = BoxContainer.AlignmentMode.Center;
        _slotRow.AddThemeConstantOverride("separation", 18);
        _slotRow.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(_slotRow);
        RebuildSlots();

        // 提示区（Boss 单件限制等；平时隐藏）
        _messageLabel = MakeLabel("", 15);
        _messageLabel.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.35f, 1f));
        _messageLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _messageLabel.Visible = false;
        vbox.AddChild(_messageLabel);

        // 收藏区（卸下目标）
        Label collTitle = MakeLabel(Txt(RestUi, "OPTION_BLEND.collection_title"), 17);
        collTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(collTitle);

        //透明容器做拖拽/滚轮的命中区；不再画深蓝色面板框。
        //⚠️ 必须是 Container（MarginContainer）：普通 Control 不会给子 HBox 布局，ScrollContainer 会塌成 0 尺寸。
        MarginContainer backdrop = new()
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _collectionBackdrop = backdrop;
        WireRelease(_collectionBackdrop);
        vbox.AddChild(_collectionBackdrop);

        HBoxContainer listRow = new()
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        listRow.AddThemeConstantOverride("separation", 2);
        _collectionBackdrop.AddChild(listRow);

        _scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            //Ignore：滚轮由本屏统一处理（收藏卡本身会拦截滚轮），避免和内置滚动打架。
            MouseFilter = MouseFilterEnum.Ignore,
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
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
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
        RebuildCollection();

        // 原版锻造同款双按钮：左下返回 / 右下确认（场景自包含皮肤/动画/音效/热键；
        // AddChild 到全屏根即由脚本自动落到窗口角落，无需定位代码）
        _back = SceneHelper.Instantiate<NBackButton>("ui/back_button");
        _confirm = SceneHelper.Instantiate<NConfirmButton>("ui/confirm_button");
        AddChild(_back);
        AddChild(_confirm); // 后加入 → 绘制在上、点击优先
        _back.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => CancelAndClose()));
        _confirm.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => CloseAndCommit()));
        WireRelease(_back);
        WireRelease(_confirm);
        _back.Enable();    // 出生为禁用并滑出屏外，必须显式启用
        _confirm.Enable();
    }

    // ============ 结构刷新 ============

    private void RebuildSlots()
    {
        foreach (Control c in _slotCells)
            c.QueueFree();
        _slotCells.Clear();

        for (int i = 0; i < _slotCount; i++)
        {
            int idx = i;
            PanelContainer cell = new();
            cell.CustomMinimumSize = new Vector2(100, 100); // 正方形槽
            cell.MouseFilter = MouseFilterEnum.Stop;

            StyleBoxFlat sb = new()
            {
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
            };
            ModelId? id = _slots[i];
            if (id is { } bossId && SpiceIsBoss(bossId))
            {
                // Boss 香料槽：金色描边以示等级区分
                sb.BgColor = new Color(0.22f, 0.2f, 0.12f, 1f);
                sb.BorderColor = new Color(0.95f, 0.8f, 0.35f, 1f);
                sb.BorderWidthBottom = 2;
                sb.BorderWidthTop = 2;
                sb.BorderWidthLeft = 2;
                sb.BorderWidthRight = 2;
            }
            else if (id == null)
            {
                sb.BgColor = new Color(0.16f, 0.16f, 0.2f, 1f);
                sb.BorderColor = new Color(0.45f, 0.45f, 0.5f, 1f);
                sb.BorderWidthBottom = 1;
                sb.BorderWidthTop = 1;
                sb.BorderWidthLeft = 1;
                sb.BorderWidthRight = 1;
            }
            else
            {
                sb.BgColor = new Color(0.2f, 0.22f, 0.16f, 1f);
                sb.BorderColor = new Color(0.75f, 0.8f, 0.5f, 1f);
                sb.BorderWidthBottom = 2;
                sb.BorderWidthTop = 2;
                sb.BorderWidthLeft = 2;
                sb.BorderWidthRight = 2;
            }
            cell.AddThemeStyleboxOverride("panel", sb);

            // 已装槽位：仅贴图（名字靠悬停浮层）；空槽显示"空槽"
            VBoxContainer content = new();
            content.Alignment = BoxContainer.AlignmentMode.Center;
            content.MouseFilter = MouseFilterEnum.Ignore;
            if (id is { } iconId && SpiceModel.TryLoadIcon(iconId) is { } iconTex)
            {
                content.AddChild(MakeIcon(iconTex, 72f));
            }
            else
            {
                Label empty = MakeLabel(Txt(RestUi, "OPTION_BLEND.slot_empty"), 14);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.VerticalAlignment = VerticalAlignment.Center;
                content.AddChild(empty);
            }
            cell.AddChild(content);

            // 已装香料的槽位本身也是拖拽源（按下即开始拖拽），空槽只是释放目标
            WirePress(cell, id != null ? idx : -1, id);
            WireInfo(cell, id);

            _slotRow.AddChild(cell);
            _slotCells.Add(cell);
        }
    }

    /// <summary>安全外壳：任何重建异常只记日志，不让拖拽/初始化链中断（界面最多缺图而非全灭）。</summary>
    private void RebuildCollection()
    {
        try
        {
            RebuildCollectionCore();
        }
        catch (Exception e)
        {
            GD.PushError($"[StS2Mod] 收藏重建异常: {e}");
        }
    }

    private void RebuildCollectionCore()
    {
        foreach (Node n in _grid.GetChildren())
            n.QueueFree();

        SpiceLoadout loadout = SpiceLoadout.Get(_owner);
        List<ModelId> equipped = _slots.Where(s => s != null).Cast<ModelId>().ToList();
        foreach (ModelId id in loadout.Owned.Where(o => !equipped.Contains(o)))
        {
            PanelContainer card = new();
            card.CustomMinimumSize = new Vector2(96, 96);
            card.MouseFilter = MouseFilterEnum.Stop;

            StyleBoxFlat sb = new()
            {
                BgColor = SpiceIsBoss(id) ? new Color(0.2f, 0.18f, 0.11f, 1f) : new Color(0.16f, 0.2f, 0.13f, 1f),
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                BorderColor = SpiceIsBoss(id) ? new Color(0.95f, 0.8f, 0.35f, 1f) : new Color(0.6f, 0.75f, 0.5f, 1f),
                BorderWidthBottom = 1,
                BorderWidthTop = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
            };
            card.AddThemeStyleboxOverride("panel", sb);

            CenterContainer cent = new();
            cent.MouseFilter = MouseFilterEnum.Ignore;
            if (SpiceModel.TryLoadIcon(id) is { } cardIcon)
                cent.AddChild(MakeIcon(cardIcon, 76f));
            card.AddChild(cent);

            WirePress(card, -1, id); // 收藏卡 = 拖拽源
            WireInfo(card, id);

            _grid.AddChild(card);
        }
    }

    private static Label MakeLabel(string text, int fontSize)
    {
        Label label = new() { Text = text };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    /// <summary>固定尺寸小图标（遗物式显示）：IgnoreSize 不被原图撑大 + 等比居中缩放。
    /// SetTexture 兜底：纹理被释放时返回无图占位，绝不抛异常崩界面。</summary>
    private static TextureRect MakeIcon(Texture2D? texture, float size)
    {
        TextureRect rect = new()
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(size, size),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (texture != null)
        {
            try
            {
                rect.Texture = texture;
            }
            catch (Exception)
            {
                // 纹理已被释放：保留空图占位
            }
        }
        return rect;
    }

    private static string SpiceTitle(ModelId id)
    {
        SpiceModel? spice = ModelDb.GetByIdOrNull<SpiceModel>(id);
        if (spice == null)
            return id.ToString();
        LocString t = new("spices", spice.TitleLocKey);
        return t.Exists() ? t.GetFormattedText() : spice.TitleLocKey;
    }

    // ============ 悬停：游戏原生 NHoverTipSet（与遗物同款面板/字体，带香料图标） ============

    private void WireInfo(Control c, ModelId? id)
    {
        if (id is not { } spiceId)
            return;
        c.MouseEntered += () => ShowSpiceHover(c, spiceId);
        c.MouseExited += () => NHoverTipSet.Remove(c);
    }

    private void ShowSpiceHover(Control anchor, ModelId id)
    {
        NHoverTipSet.Remove(anchor); // 防御：重复进入先清
        SpiceModel? spice = ModelDb.GetByIdOrNull<SpiceModel>(id);
        if (spice == null)
            return;

        LocString title = new("spices", spice.TitleLocKey);
        string effect = _grade is { } grade ? spice.GetEffectText(grade) : "";
        if (effect.Length == 0)
            return;

        Texture2D? icon = SpiceModel.TryLoadIcon(id);
        NHoverTipSet? tip = NHoverTipSet.CreateAndShow(anchor,
            new IHoverTip[] { new HoverTip(title, effect, icon) });
        tip?.SetGlobalPosition(anchor.GetGlobalRect().Position + new Vector2(0, anchor.GetGlobalRect().Size.Y + 10f));
    }

    // ============ 拖拽（信号驱动：按下记录源 / 松开命中判定） ============

    /// <summary>任意交互控件上的 释放/鼠标移动 都要处理（拖到任何地方松开都不丢，移动时幽灵跟随）。</summary>
    private void WireRelease(Control c)
    {
        c.GuiInput += OnAnyPointer;
    }

    /// <summary>拖拽源（收藏卡 / 已装香料的槽位）：按下即开始（含幽灵显示），松开即判定。</summary>
    private void WirePress(Control c, int fromSlot, ModelId? id)
    {
        c.GuiInput += e =>
        {
            if (e is InputEventMouseMotion mm && _dragging)
            {
                UpdateGhost(mm.GlobalPosition);
                return;
            }
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp } or InputEventMouseButton { ButtonIndex: MouseButton.WheelDown })
            {
                HandleWheel(e);
                return;
            }
            if (e is not InputEventMouseButton mb || mb.ButtonIndex != MouseButton.Left)
                return;
            if (mb.Pressed)
            {
                if (id != null)
                {
                    _dragging = true;
                    _dragFromSlot = fromSlot;
                    _dragId = id;
                    ShowGhost(mb.GlobalPosition, id);
                }
            }
            else if (_dragging)
            {
                EndDrag(mb.GlobalPosition);
            }
        };
    }

    private void OnAnyPointer(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && _dragging)
        {
            UpdateGhost(mm.GlobalPosition);
            return;
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp } or InputEventMouseButton { ButtonIndex: MouseButton.WheelDown })
        {
            HandleWheel(e);
            return;
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } mb && _dragging)
            EndDrag(mb.GlobalPosition);
    }

    /// <summary>滚轮滚动收藏区（卡片拦截了原生滚轮事件，这里统一转发）。</summary>
    private void HandleWheel(InputEvent e)
    {
        if (_scroll == null || e is not InputEventMouseButton mb)
            return;
        if (_collectionBackdrop == null || !_collectionBackdrop.GetGlobalRect().HasPoint(mb.GlobalPosition))
            return; // 只在收藏区内滚动
        float step = mb.ButtonIndex == MouseButton.WheelUp ? -70f : 70f;
        _scroll.ScrollVertical += (int)step;
        GetViewport().SetInputAsHandled();
    }


    // ---- 幽灵视觉（跟随鼠标的半透明香料卡） ----

    private void EnsureGhost()
    {
        if (_ghost != null)
            return;
        _ghost = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore, // 绝不挡指针/落点判定
        };
        StyleBoxFlat sb = new()
        {
            BgColor = new Color(0.85f, 0.9f, 0.7f, 0.55f), // 半透明浅色底
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            BorderColor = new Color(1f, 1f, 0.9f, 0.8f),
            BorderWidthBottom = 2,
            BorderWidthTop = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
        };
        _ghost.AddThemeStyleboxOverride("panel", sb);
        _ghostIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(72f, 72f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _ghost.AddChild(_ghostIcon);
        AddChild(_ghost); // 最后添加 → 最顶层
        _ghost.Visible = false;
    }

    private void ShowGhost(Vector2 globalPos, ModelId spiceId)
    {
        EnsureGhost();
        if (SpiceModel.TryLoadIcon(spiceId) is { } tex)
            _ghostIcon.Texture = tex;
        _ghost!.Position = GhostOffset(globalPos);
        _ghost.Visible = true;
    }

    private void UpdateGhost(Vector2 globalPos)
    {
        if (_ghost is { Visible: true })
            _ghost.Position = GhostOffset(globalPos);
    }

    private void HideGhost()
    {
        if (_ghost != null)
            _ghost.Visible = false;
    }

    private Vector2 GhostOffset(Vector2 globalPos)
    {
        // 根控件与视口同原点（全屏铺满），偏移鼠标右下少许并限制不出屏
        float x = Mathf.Min(globalPos.X + 18f, Mathf.Max(0f, Size.X - 200f));
        float y = Mathf.Min(globalPos.Y + 24f, Mathf.Max(0f, Size.Y - 64f));
        return new Vector2(x, y);
    }

    private void EndDrag(Vector2 globalPos)
    {
        if (!_dragging)
            return;
        _dragging = false;
        HideGhost();
        if (_dragId is not { } id)
            return;

        // 1) 槽位命中：空=安装/移动；已占=替换/互换
        for (int i = 0; i < _slotCells.Count; i++)
        {
            if (_slotCells[i].GetGlobalRect().HasPoint(globalPos))
            {
                DropToSlot(i, _dragFromSlot, id);
                return;
            }
        }

        // 2) 收藏区命中：装备源=卸下；收藏源=原样放回（无操作）
        if (_dragFromSlot >= 0 && _collectionBackdrop.GetGlobalRect().HasPoint(globalPos))
        {
            _slots[_dragFromSlot] = null;
            RebuildSlots();
            RebuildCollection();
            return;
        }

        // 3) 其他位置：放弃
    }

    private void DropToSlot(int targetSlot, int fromSlot, ModelId id)
    {
        // Boss 香料件数限制：判【工作槽】而非持久化负载（卸下后工作槽已无 boss 时应允许重装）。
        // 默认上限 1 件；外部 provider（海克斯符文等）可放宽（见 SpiceInterop）。
        if (fromSlot < 0 && SpiceIsBoss(id)
            && CountBossInWorkingSlots() >= SpiceInterop.GetBossEquipCap(_owner))
        {
            ShowMessage("OPTION_BLEND.boss_limit");
            return;
        }

        ModelId? targetId = _slots[targetSlot];

        if (fromSlot >= 0)
        {
            if (fromSlot == targetSlot)
                return;
            // 装备→槽：已占=互换；空=移动
            _slots[fromSlot] = targetId;
            _slots[targetSlot] = id;
        }
        else
        {
            // 收藏→槽：已占=替换（旧香料回收藏，收藏=Owned 推导无需动作）；空=安装
            _slots[targetSlot] = id;
        }

        ClearMessage();
        RebuildSlots();
        RebuildCollection();
    }

    private void ShowMessage(string locKey)
    {
        if (_messageLabel == null)
            return;
        _messageLabel.Text = Txt(RestUi, locKey);
        _messageLabel.Visible = true;
    }

    private void ClearMessage()
    {
        if (_messageLabel != null)
            _messageLabel.Visible = false;
    }

    private static bool SpiceIsBoss(ModelId id) =>
        ModelDb.GetByIdOrNull<SpiceModel>(id) is { IsBossSpice: true };

    /// <summary>工作槽里已有几件 Boss 香料（卸下后即不再占位）。</summary>
    private int CountBossInWorkingSlots()
    {
        int count = 0;
        for (int i = 0; i < _slotCount && i < _slots.Length; i++)
        {
            if (_slots[i] is { } id && SpiceIsBoss(id))
                count++;
        }
        return count;
    }

    // ============ 关闭 ============

    /// <summary>返回/取消：回退所有改动（工作槽位是副本，Owned/Equipped 未动），结果置 null。</summary>
    private void CancelAndClose()
    {
        HideGhost();
        _dragging = false;
        if (_result.TrySetResult(null))
        {
            if (NOverlayStack.Instance != null)
                NOverlayStack.Instance.Remove(this);
        }
    }

    private void CloseAndCommit()
    {
        List<ModelId?> snapshot = new(_slotCount);
        for (int i = 0; i < _slotCount; i++)
            snapshot.Add(_slots[i]);
        if (_result.TrySetResult(snapshot))
        {
            if (NOverlayStack.Instance != null)
                NOverlayStack.Instance.Remove(this);
        }
    }
}
