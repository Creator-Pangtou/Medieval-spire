using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Localization;
using TrainerMod.Systems;

namespace TrainerMod.UI;

/// <summary>
/// 野兽头顶的指令栏 —— **完整照搬原 TrainerMod 的 `CommandSlotHud` 实现**
/// （那套功能已在实机验证过）：
///
///  · 每只野兽一个**普通 `Control` 挂件**，放在静态字典里（`Widgets` / `SlotByWidget` / `BeastByWidget`…）；
///  · 挂件根节点 `MouseFilter = Stop` —— **必须能收鼠标事件**，`MouseEntered/Exited`
///    用来弹卡牌提示、并把自己作为拖拽目标报给 `NTargetManager`；
///  · 84×117 **圆角虚线框**（像素级画成 `ImageTexture`），有指令时叠一张迷你卡；
///  · 拖牌悬停时把该格虚线框换成绿色；
///  · 位置从野兽的 `Hitbox` 推导（`Position.X + Size.X/2` / `Position.Y`），缓存进 `WidgetPositions`；
///  · 迷你卡先记进 `PendingCards`，**入树后** `UpdateVisuals(None, Normal)` 刷新一次再显示
///    （不刷的话卡面是空的 —— 原实现就踩过这个）。
///
/// 与其它系统的接口：
///  · <see cref="Refresh"/> 在唤醒 / 交付 / 摆位 / 巡检时重建挂件；
///  · <see cref="PollHover"/> 由 `NTargetManager._Process` 后置调用（拖拽目标兜底）；
///  · <see cref="GetSlotGlobalPosition"/> 给 `CommandPile` 算"牌飞向哪里"；
///  · <see cref="GetBeastForWidget"/> 给目标解析补丁用。
/// </summary>
internal static class CommandSlotBar
{
    public const string NodeName = "TrainerCommandSlots";

    private const float SlotWidth = 84f;
    private const float SlotHeight = 117f;
    private const float SlotGap = 8f;

    // 本能读数放在框外，保留卡框本身作为拖放区域和飞牌定位基准。
    private const float MeterGap = 2f;
    private const float MeterHeight = 28f;
    private const float MeterTop = SlotHeight + MeterGap;
    private const float GapAboveHitbox = 8f;

    private const float MiniCardWidth = 74f;

    private static readonly Color HighlightColor = new(0.35f, 1f, 0.45f, 1f);

    // ── 原实现的状态字典 ──
    private static readonly Dictionary<Creature, Control> Widgets = new();
    private static readonly Dictionary<Creature, Vector2> WidgetPositions = new();
    private static readonly Dictionary<Control, List<BeastCommandPower.Slot?>> SlotByWidget = new();
    private static readonly Dictionary<Control, Creature> BeastByWidget = new();
    private static readonly Dictionary<Control, List<TextureRect>> Highlights = new();
    private static readonly Dictionary<Control, List<NCard>> PendingCards = new();
    private static readonly Dictionary<Control, (int Count, int Version)> Content = new();
    private static readonly Dictionary<Control, (int Version, int Scans)> Stale = new();

    public static bool HasWidgets => Widgets.Count != 0;
    private static Control? HoveredWidget;
    private static TrainerCommandCard? shownCommand;
    private static double refreshIn;

    internal static bool IsCommandTarget(CardModel? card, Creature beast) =>
        card is TrainerCommandCard { CanTargetOwnBeast: true } &&
        BeastCommands.IsOwnedBeast(beast, card.Owner) && card.CanPlayTargeting(beast);

    internal static void UpdateTargetFrames(double delta)
    {
        if (!HasWidgets) return;
        var command = Patches.CommandTargeting.DraggedCard as TrainerCommandCard;
        if (command == null && HoveredWidget != null && NTargetManager.Instance?.IsInSelection != true)
        {
            HighlightDrop(null);
            HoveredWidget = null;
        }
        if (command == null && shownCommand == null) return;
        if (shownCommand == command && (refreshIn -= delta) > 0) return;
        shownCommand = command;
        refreshIn = 0.08;
        foreach (var (beast, widget) in Widgets)
        {
            if (!GodotObject.IsInstanceValid(widget) || !widget.IsInsideTree()) continue;
            bool show = command != null && widget.IsVisibleInTree() && IsCommandTarget(command, beast);
            var frame = widget.GetNodeOrNull<Control>("CommandTargetFrame");
            if (show && frame == null) frame = CreateTargetFrame(widget);
            if (frame != null && frame.Visible != show) frame.Visible = show;
        }
    }

    private static Control? CreateTargetFrame(Control widget)
    {
        // Copy only the native corner artwork. The creature keeps its own selection and tweens.
        var source = widget.GetParent().GetNodeOrNull<NSelectionReticle>("%SelectionReticle");
        if (source == null) return null;
        const float scale = 0.72f;
        // NSelectionReticle._Ready resets its opacity. Keep only the four
        // anchored corners and their shadows under a plain, non-interactive root.
        var frame = new Control
        {
            Name = "CommandTargetFrame",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = (widget.Size + new Vector2(22, 18)) / scale,
            Scale = Vector2.One * scale,
            Position = new Vector2(-11, -9),
        };
        foreach (var corner in source.GetChildren().OfType<TextureRect>())
            frame.AddChild(corner.Duplicate(0));
        widget.AddChild(frame);
        return frame;
    }

    private static Texture2D? _dashedFrame;
    private static IHoverTip? _emptySlotTip;

    private static Texture2D? DashedFrame => _dashedFrame ??= BuildDashedFrame();

    private static int SlotCountOf(Creature beast)
    {
        return BeastCommands.GetCommandPower(beast)?.SlotCount ?? 0;
    }

    private static float RowWidth(int slots)
    {
        if (slots <= 0) return 0f;
        return slots * SlotWidth + (slots - 1) * SlotGap;
    }

    // ───────────────────────── 对外接口 ─────────────────────────

    /// <summary>重建某只野兽头顶的指令栏（内容或栏位数变了就调它）。</summary>
    public static void Refresh(Creature? beast)
    {
        try
        {
            if (beast == null || BeastLayout.Remote(beast.PetOwner ?? beast.Player)) return;
            if (beast.IsDead) { Forget(beast); return; }

            var room = NCombatRoom.Instance;
            var beastNode = room?.GetCreatureNode(beast);
            if (beastNode == null || !GodotObject.IsInstanceValid(beastNode)) return;

            int slots = SlotCountOf(beast);
            var power = BeastCommands.GetCommandPower(beast);
            int version = power?.Version ?? 0;

            if (Widgets.TryGetValue(beast, out var existing) && GodotObject.IsInstanceValid(existing)
                && Content.TryGetValue(existing, out var content)
                && content.Count == slots && content.Version == version)
            {
                //内容没变，但**位置可能被作废了**（摆位/缩放改过）：这里补一次重定位，
                //否则会一直用第一次（缩放还没生效时）算出来的旧坐标 —— 实机表现就是
                //"空槽位置不对，填了指令才跳到理想位置"。
                if (!WidgetPositions.TryGetValue(beast, out Vector2 cached))
                {
                    cached = WidgetPosition(beastNode, beast, slots);
                    WidgetPositions[beast] = cached;
                }
                existing.Position = cached;
                UpdateMeter(beast);
                return;
            }

            Forget(beast);

            if (slots <= 0) return;

            Control widget = BuildWidget(beast, slots);
            widget.Name = beast.IsPlayer ? BeastLayout.PlayerSlotBarNodeName : NodeName;
            beastNode.AddChild(widget);
            FlushPendingCards(widget);

            if (!WidgetPositions.TryGetValue(beast, out Vector2 pos))
            {
                pos = WidgetPosition(beastNode, beast, slots);
                WidgetPositions[beast] = pos;
            }
            widget.Position = pos;

            Widgets[beast] = widget;
            BeastByWidget[widget] = beast;
            Content[widget] = (slots, version);
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to refresh command slot hud: {e.Message}", 2);
        }
    }

    // 每半秒检查一次。同一版本持续三次不一致才重建，留足 0.85 秒的换牌动画时间。
    internal static void CheckWidget(Creature beast)
    {
        var power = BeastCommands.GetCommandPower(beast);
        if (power == null || !beast.IsAlive)
        {
            Forget(beast);
            return;
        }
        if (!Widgets.TryGetValue(beast, out var widget) || !GodotObject.IsInstanceValid(widget))
        {
            Refresh(beast);
            return;
        }
        // The relic inventory may wrap after a resize or gaining a relic in combat.
        if (beast.Monster is BeastModel { Ancient.Id: "diplodocus" } &&
            widget.GetParent() is NCreature node && node.IsInsideTree())
        {
            var position = WidgetPosition(node, beast, power.SlotCount);
            if (!widget.Position.IsEqualApprox(position))
                widget.Position = WidgetPositions[beast] = position;
        }
        if (Content.TryGetValue(widget, out var content) && content == (power.SlotCount, power.Version)
            && SlotByWidget.TryGetValue(widget, out var displayed) && displayed.Count > 0
            && ReferenceEquals(displayed[0], power.Peek(0)))
        {
            Stale.Remove(widget);
            return;
        }
        int scans = Stale.TryGetValue(widget, out var last) && last.Version == power.Version ? last.Scans + 1 : 1;
        Stale[widget] = (power.Version, scans);
        if (scans < 3) return;
        Content.Remove(widget);
        Refresh(beast);
    }

    /// <summary>
    /// 延迟重建（原实现的 `DelayRefresh(…, 0.85f)`）：
    /// 交付的牌要先播完"飞进槽"的过场，槽内容才切换，否则迷你卡会提前跳出来。
    /// 纯 UI 计时，不驱动任何游戏状态。
    /// </summary>
    public static void DelayRefresh(Creature? beast, float seconds)
    {
        try
        {
            if (beast == null || BeastLayout.Remote(beast.PetOwner ?? beast.Player)) return;
            if (beast.IsDead) { Forget(beast); return; }

            var node = BeastLayout.GetBeastNode(beast);
            if (node == null || !GodotObject.IsInstanceValid(node))
            {
                Refresh(beast);
                return;
            }

            //用 `SceneTreeTimer.Timeout`（普通 C# 事件）而不是 `Tween.TweenCallback(Callable)`：
            //后者会把委托包成 Godot Callable，实测在日志里刷
            //`The type is not supported for conversion to/from Variant: 'System.Threading.Tasks.Task'`。
            var tree = node.GetTree();
            if (tree == null)
            {
                Refresh(beast);
                return;
            }

            // 连续交付时，上一张牌的计时器不能提前显示后来的替换牌。
            var power = BeastCommands.GetCommandPower(beast);
            int? version = power?.Version;
            tree.CreateTimer(seconds).Timeout += () =>
            {
                if (power == BeastCommands.GetCommandPower(beast) && power?.Version == version)
                    Refresh(beast);
            };
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to delay command slot refresh: {e.Message}", 2);
            Refresh(beast);
        }
    }

    /// <summary>位置变了（整场重排 / 野兽被摆位）时把它作废，下一次 <see cref="Refresh"/> 重算。</summary>
    public static void ForgetPosition(Creature? beast)
    {
        if (beast != null) WidgetPositions.Remove(beast);
    }

    public static void Forget(Creature? beast)
    {
        if (beast == null || !Widgets.TryGetValue(beast, out var widget)) return;

        Widgets.Remove(beast);
        SlotByWidget.Remove(widget);
        BeastByWidget.Remove(widget);
        Highlights.Remove(widget);
        PendingCards.Remove(widget);
        Content.Remove(widget);
        Stale.Remove(widget);

        if (HoveredWidget == widget) HoveredWidget = null;

        if (GodotObject.IsInstanceValid(widget))
        {
            NHoverTipSet.Remove(widget);
            widget.Hide(); // QueueFree 在帧末执行，换牌时先隐藏旧卡。
            widget.QueueFree();
        }
    }

    /// <summary>这个节点是不是某个野兽的指令栏；是的话返回那只野兽。</summary>
    public static Creature? GetBeastForWidget(Node? node)
    {
        return node is Control control && BeastByWidget.TryGetValue(control, out var beast) ? beast : null;
    }

    /// <summary>
    /// 指令牌堆的"飞向哪里"：**这张牌所在的那一格**的中心。
    ///
    /// ⚠️ 必须按牌找，不能只返回"第一只野兽的槽"——否则交给鹰/熊的牌会全部飞向狼的格子
    /// （实机踩过：鹰和熊的交付动画都飞到狼那边）。
    /// 找不到（还没写进槽）时退回第一只己方野兽的槽。
    /// </summary>
    public static Vector2? GetSlotGlobalPosition(CardModel? card, Player? owner)
    {
        try
        {
            if (owner == null) return null;

            Control? first = null;

            foreach (var pair in Widgets)
            {
                if (!BeastCommands.IsOwnedBeast(pair.Key, owner)) continue;

                var widget = pair.Value;
                if (!GodotObject.IsInstanceValid(widget)) continue;

                first ??= widget;

                if (card == null) continue;

                var power = BeastCommands.GetCommandPower(pair.Key);
                if (power == null) continue;

                for (int i = 0; i < power.PeekCount(); i++)
                {
                    if (power.Peek(i)?.LiveCard != card) continue;

                    return widget.GlobalPosition
                        + new Vector2(i * (SlotWidth + SlotGap) + SlotWidth * 0.5f, SlotHeight * 0.5f);
                }
            }

            if (first != null) return first.GlobalPosition + first.Size * 0.5f;
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to resolve command slot position: {e.Message}", 2);
        }
        return null;
    }

    /// <summary>没有具体卡牌时的"飞向哪里"：这只玩家第一只野兽的槽中心。</summary>
    public static Vector2? GetSlotGlobalPosition(Player? owner)
    {
        try
        {
            if (owner == null) return null;

            foreach (var pair in Widgets)
            {
                if (!BeastCommands.IsOwnedBeast(pair.Key, owner)) continue;

                var widget = pair.Value;
                if (GodotObject.IsInstanceValid(widget))
                {
                    return widget.GlobalPosition + widget.Size * 0.5f;
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to resolve command slot position: {e.Message}", 2);
        }
        return null;
    }

    /// <summary>
    /// 拖牌时把鼠标在槽上的位置转告给目标管理器（`NTargetManager._Process` 后置调用）。
    /// 拖动时和确认时使用同一判定区域，松手无需等待下一帧。
    /// </summary>
    public static void PollHover(Vector2? release = null)
    {
        if (!HasWidgets) return;
        try
        {
            var manager = NTargetManager.Instance;
            if (manager == null || !manager.IsInSelection) return;
            var card = Patches.CommandTargeting.DraggedCard;
            if (!TrainerCard.CanTargetBeasts(card)) return;
            bool command = card is TrainerCommandCard && Patches.CommandTargeting.IsMousePlay(card);
            if (release.HasValue && !command) return;
            var beast = CommandDrop(card.Owner, release, command);
            var next = beast != null ? Widgets[beast] : null;
            HighlightDrop(beast);
            if (HoveredWidget != null && HoveredWidget != next && GodotObject.IsInstanceValid(HoveredWidget)
                && Patches.TargetHoverPollPatch.Current(manager) == HoveredWidget)
                manager.OnNodeUnhovered(HoveredWidget);
            if (next != null && Patches.TargetHoverPollPatch.Current(manager) != next)
                manager.OnNodeHovered(next);
            HoveredWidget = next;
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] command slot hover poll failed: {e.Message}", 2);
        }
    }

    // ───────────────────────── 构建挂件（原 BuildWidget） ─────────────────────────

    public static void UpdateMeter(Creature beast)
    {
        if (Widgets.TryGetValue(beast, out var widget) && GodotObject.IsInstanceValid(widget)
            && widget.GetNodeOrNull<Label>("Instinct") is { } label && BeastCommands.GetCommandPower(beast) is { } p)
            SetMeter(label,p);
    }

    internal static string MeterText(BeastCommandPower? power) =>
        $"{power?.Instinct ?? 0}/{power?.Threshold ?? BeastCommandPower.DefaultThreshold}";

    private static void SetMeter(Label label, BeastCommandPower? power)
    {
        label.Text = MeterText(power);
        label.Modulate = power != null && power.Instinct >= power.Threshold ? new Color("ffd567") : new Color("a4f4ed");
    }

    private static Control BuildWidget(Creature beast, int slots)
    {
        float rowWidth = RowWidth(slots);
        var widget = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(rowWidth, SlotHeight),
            Size = new Vector2(rowWidth, SlotHeight),
            ZIndex = 0, // 与战斗单位同层，避免覆盖手牌和悬浮界面。
        };

        var capturedSlots = new List<BeastCommandPower.Slot?>();
        var highlights = new List<TextureRect>();

        var power = BeastCommands.GetCommandPower(beast);

        for (int i = 0; i < slots; i++)
        {
            var origin = new Vector2(i * (SlotWidth + SlotGap), 0f);
            var slot = power?.Peek(i);
            bool occupied = slot != null && !slot.IsEmpty;

            var frame = MakeFrameTextureRect(origin);
            widget.AddChild(frame);

            var highlight = MakeFrameTextureRect(origin);
            highlight.SelfModulate = HighlightColor;
            highlight.Visible = false;
            widget.AddChild(highlight);
            highlights.Add(highlight);

            capturedSlots.Add(slot);

            if (occupied)
            {
                AddMiniCard(widget, beast, slot!, origin);
            }
        }

        SlotByWidget[widget] = capturedSlots;
        Highlights[widget] = highlights;
        BeastByWidget[widget] = beast;

        widget.MouseEntered += () =>
        {
            ShowTip(widget);
            NotifyTargeting(widget, hovered: true);
        };
        widget.MouseExited += () =>
        {
            HideTip(widget);
            NotifyTargeting(widget, hovered: false);
        };

        // AddPet 会先创建空栏，再挂载指令状态。无论时序如何都要保留读数节点。
        var meter = new Label
        {
            Name = "Instinct",
            Position = new Vector2(-14f, MeterTop),
            Size = new Vector2(rowWidth + 28f, MeterHeight),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        meter.AddThemeFontSizeOverride("font_size", 20);
        meter.AddThemeConstantOverride("outline_size", 6);
        meter.AddThemeColorOverride("font_outline_color", Colors.Black);
        SetMeter(meter, power);
        // 点数独立响应悬停，避免沿用上方指令牌的预览和拖放行为。
        meter.MouseEntered += () =>
        {
            if (NPlayerHand.Instance is { InCardPlay: true } || NTargetManager.Instance is { IsInSelection: true })
                return;
            HideTip(widget);
            var instinct = TrainerMod.Content.TrainerHoverTips.InstinctFor(power?.Threshold ?? BeastCommandPower.DefaultThreshold);
            if (power is { Rank: > 0 })
                NHoverTipSet.CreateAndShow(meter, new List<IHoverTip> {
                    instinct, TrainerMod.Content.TrainerHoverTips.Position(power.Rank, power.Enhanced)
                }, HoverTipAlignment.Right);
            else
                NHoverTipSet.CreateAndShow(meter, instinct, HoverTipAlignment.Right);
        };
        meter.MouseExited += () => HideTip(meter);
        meter.TreeExiting += () => HideTip(meter);
        widget.AddChild(meter);
        return widget;
    }

    private static TextureRect MakeFrameTextureRect(Vector2 origin)
    {
        return new TextureRect
        {
            Texture = DashedFrame,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = origin,
            Size = new Vector2(SlotWidth, SlotHeight),
        };
    }

    private static void AddMiniCard(Control parent, Creature beast, BeastCommandPower.Slot slot, Vector2 origin)
    {
        try
        {
            if (slot.LiveCard?.ClonePreservingMutability() is not CardModel model)
                throw new InvalidOperationException("No command preview");
            if (model is TrainerCommandCard command) command.PreviewActor = beast;
            var nCard = NCard.Create(model, ModelVisibility.Visible);
            if (nCard == null) throw new InvalidOperationException("No preview node");

            var holder = NPreviewCardHolder.Create(nCard, false, false);
            if (holder == null)
            {
                nCard.QueueFree();
                throw new InvalidOperationException("No preview holder");
            }

            holder.SetCardScale(Vector2.One * (MiniCardWidth / NCard.defaultSize.X));
            holder.MouseFilter = Control.MouseFilterEnum.Ignore;
            parent.AddChild(holder);
            holder.Position = origin + new Vector2(SlotWidth, SlotHeight) * 0.5f;

            if (!PendingCards.TryGetValue(parent, out var list))
            {
                list = [];
                PendingCards[parent] = list;
            }
            list.Add(nCard);

            ConnectCardTip(holder, parent);
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerCommand] mini card fallback '{slot.CardId}': {e.Message}", 2);
            string title = slot.CardId.Entry;
            try { title = slot.LiveCard?.Title ?? title; } catch (Exception) { }
            parent.AddChild(new Label
            {
                Text = title, Position = origin, Size = new Vector2(SlotWidth, SlotHeight),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }
    }

    /// <summary>迷你卡在**入树之后**要刷新一次视觉，否则卡面是空的（原实现同款）。</summary>
    private static void FlushPendingCards(Control widget)
    {
        if (!PendingCards.TryGetValue(widget, out var cards)) return;

        PendingCards.Remove(widget);

        foreach (var card in cards)
        {
            try
            {
                if (GodotObject.IsInstanceValid(card))
                {
                    card.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
                }
            }
            catch (Exception e)
            {
                Log.Warn($"[TrainerMod] failed to refresh command card visuals: {e.Message}", 2);
            }
        }
    }

    /// <summary>
    /// 槽挂在野兽头顶，而不是"Hitbox 顶边之上"。
    ///
    /// ⚠️ **不能用 `Hitbox`**：借来的原版模型（尤其熊的 `ceremonial_beast`）Hitbox 远大于视觉，
    /// 用它的顶边会把槽顶到屏幕外（实机踩过：熊的两格飞到画面最上方）。
    /// 这里用 **`Visuals.Bounds` × `Visuals.Scale`**：Bounds 是贴图非透明区域的局部矩形，
    /// 乘上视觉缩放才是它在 `NCreature` 局部空间里的真实位置。
    /// </summary>
    private static Vector2 WidgetPosition(NCreature node, Creature beast, int slots)
    {
        float centerX = 0f;
        float topY = -220f;

        try
        {
            var visuals = node.Visuals;
            var bounds = visuals?.Bounds;

            if (bounds != null && bounds.Size.Y >= 1f && visuals != null)
            {
                float sx = visuals.Scale.X; // 可能为负（水平镜像）
                float sy = visuals.Scale.Y;
                centerX = (bounds.Position.X + bounds.Size.X * 0.5f) * sx;
                topY = bounds.Position.Y * sy;
            }
            else if (node.Hitbox != null && node.Hitbox.Size.X >= 1f)
            {
                centerX = node.Hitbox.Position.X + node.Hitbox.Size.X * 0.5f;
                topY = node.Hitbox.Position.Y;
            }
        }
        catch
        {
            // 节点还没就绪就用兜底值。
        }

        float rowWidth = RowWidth(slots);
        if (beast.Monster is BeastModel { Ancient: { Id: "diplodocus" } form })
        {
            float hudBottom = 0;
            if (node.IsInsideTree())
            {
                var viewport = node.GetViewportRect();
                hudBottom = viewport.Position.Y + viewport.Size.Y * .15f;
                var relics = MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.RelicInventory;
                if (relics?.GetParent() is CanvasItem parent && parent.IsInsideTree())
                    hudBottom = Math.Max(hudBottom,
                        (parent.GetGlobalTransformWithCanvas() * relics.GetBottomOfInventory()).Y);
            }
            return DiplodocusPosition(form.Scale, rowWidth,
                node.IsInsideTree() ? node.GetGlobalTransformWithCanvas() : Transform2D.Identity, hudBottom);
        }
        float y = topY - MeterTop - MeterHeight - GapAboveHitbox;
        if (beast.Monster is BeastModel { Anchor: BeastAnchor.Overhead } && node.IsInsideTree())
            y = BelowRelics(y, node.GetGlobalTransformWithCanvas(), node.GetViewportRect());
        return new Vector2(centerX - rowWidth * 0.5f, y);
    }

    internal static Vector2 DiplodocusPosition(float scale, float width, Transform2D canvas, float hudBottom)
    {
        // Resting ring clasp (366, 1294) relative to the foot origin (360, 1864).
        // Keep the meter clear of the clasp and the drag target stationary during stomps.
        float y = -570f * scale - MeterTop - MeterHeight - GapAboveHitbox;
        if (hudBottom > 0 && canvas.Y.Y > 0)
            y = Math.Max(y, (hudBottom + 12f - canvas.Origin.Y) / canvas.Y.Y);
        return new Vector2(6f * scale - width / 2, y);
    }

    internal static float BelowRelics(float y, Transform2D canvas, Rect2 viewport)
    {
        // Keep the top corners below the HUD even when combat is scaled.
        if (canvas.Y.Y <= 0 || viewport.Size.Y <= 0) return y;
        float limit = viewport.Position.Y + viewport.Size.Y * .082f;
        return Math.Max(y, (limit - canvas.Origin.Y) / canvas.Y.Y);
    }

    // ───────────────────────── 提示与目标 ─────────────────────────

    private static void ConnectCardTip(Node node, Control anchor)
    {
        if (node is Control control)
        {
            control.MouseEntered += () => ShowTip(anchor);
            control.MouseExited += () => NHoverTipSet.Remove(anchor);
        }

        foreach (Node child in node.GetChildren(false))
        {
            ConnectCardTip(child, anchor);
        }
    }

    private static void ShowTip(Control widget)
    {
        try
        {
            HideTip(widget);

            var slots = SlotByWidget.TryGetValue(widget, out var list) ? list : null;

            // 鼠标落在第几格：按 X 算（熊有两格）。
            int index = 0;
            if (slots != null && slots.Count > 1)
            {
                float localX = widget.GetGlobalMousePosition().X - widget.GlobalPosition.X;
                index = Math.Clamp((int)MathF.Floor(localX / (SlotWidth + SlotGap)), 0, slots.Count - 1);
            }

            var slot = slots != null && index < slots.Count ? slots[index] : null;

            if (slot == null || slot.IsEmpty)
            {
                NHoverTipSet.CreateAndShow(widget, EmptySlotTip(), HoverTipAlignment.Right);
                return;
            }

            var model = slot.LiveCard?.ClonePreservingMutability() as CardModel;
            if (model == null) return;

            if (model is TrainerCommandCard command)
                command.PreviewActor = GetBeastForWidget(widget);
            NHoverTipSet.CreateAndShow(widget, HoverTipFactory.FromCard(model), HoverTipAlignment.Right);
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to show command hover tip: {e.Message}", 2);
        }
    }

    private static void HideTip(Control widget)
    {
        try
        {
            NHoverTipSet.Remove(widget);
        }
        catch
        {
            // 忽略。
        }
    }

    private static IHoverTip EmptySlotTip()
    {
        return _emptySlotTip ??= new HoverTip(
            new LocString("cards", TrainerStrings.Prefix + "SLOT_EMPTY.title"),
            new LocString("cards", TrainerStrings.Prefix + "SLOT_EMPTY.description"),
            null);
    }

    internal static void HighlightDrop(Creature? selected)
    {
        foreach (var (beast, widget) in Widgets)
            SetHighlight(widget, beast == selected);
    }

    internal static string DescribeSlots(Player owner)
    {
        var slots = new List<string>();
        foreach (var (beast, widget) in Widgets)
        {
            if (!BeastCommands.IsOwnedBeast(beast, owner)) continue;
            if (!GodotObject.IsInstanceValid(widget) || !widget.IsVisibleInTree())
            {
                slots.Add($"{beast.LogName}:hidden");
                continue;
            }
            var canvas = widget.GetGlobalTransformWithCanvas();
            slots.Add($"{beast.LogName}:{canvas.Origin}..{canvas * widget.Size}");
        }
        return $"owned={BeastCommands.GetBeasts(owner).Count} slots=[{string.Join(";", slots)}]";
    }

    internal static Creature? CommandDrop(Player owner, Vector2? viewportPosition = null, bool expanded = true,
        bool snap = false, Creature? latched = null)
    {
        Creature? closest = null;
        Creature? retained = null;
        float best = float.PositiveInfinity;
        foreach (var (beast, slot) in Widgets)
        {
            if (!GodotObject.IsInstanceValid(slot) || !slot.IsVisibleInTree() ||
                !BeastCommands.IsOwnedBeast(beast, owner)) continue;
            var transform = slot.GetGlobalTransformWithCanvas();
            var point = viewportPosition ?? slot.GetViewport().GetMousePosition();
            float distance = DropDistance(slot.Size, transform, point, expanded, snap ? 12 : 0);
            // 退出范围只保留旧目标，不能抢走已进入另一栏的手势。
            if (snap && beast == latched && float.IsFinite(DropDistance(slot.Size, transform, point, true, 40)))
                retained = beast;
            if (distance >= best) continue;
            best = distance;
            closest = beast;
        }
        return closest ?? retained;
    }

    internal static float DropDistance(Vector2 size, Transform2D transform, Vector2 point, bool expanded = true, float extra = 0)
    {
        var local = transform.AffineInverse() * point;
        var rect = new Rect2(Vector2.Zero, size);
        if (expanded) rect = rect.GrowIndividual(26 + extra, 26 + extra, 26 + extra, 32 + extra);
        return rect.HasPoint(local) ? point.DistanceSquaredTo(transform * (size * .5f)) : float.PositiveInfinity;
    }

    internal static Vector2 SnapArrow(Creature? target, Vector2 pointer)
    {
        if (target == null || !Widgets.TryGetValue(target, out var slot) ||
            !GodotObject.IsInstanceValid(slot) || !slot.IsVisibleInTree()) return pointer;
        var center = slot.GetGlobalTransformWithCanvas() * (slot.Size * .5f);
        return pointer.Lerp(center, .7f);
    }

    // 使用战斗中央的原生卡牌容器。展示副本不进牌堆，不触发打出或生成事件。
    internal static void ShowExecuting(TrainerCommandCard live, Creature beast)
    {
        NCard? preview = null;
        try
        {
            if (NCombatRoom.Instance?.Ui?.CardPreviewContainer is not { } container ||
                !container.IsInsideTree() || live.ClonePreservingMutability() is not CardModel copy) return;
            if (copy is TrainerCommandCard command) command.PreviewActor = beast;
            preview = NCard.Create(copy, ModelVisibility.Visible);
            if (preview == null) return;
            // 连续执行时只保留当前指令，避免多张旧指令把新牌挤出屏幕中央。
            const string previewName = "TrainerExecutingCommand";
            if (container.GetNodeOrNull<NCard>(previewName) is { } previous)
            {
                container.RemoveChild(previous);
                previous.QueueFree();
            }
            preview.Name = previewName;
            preview.MouseFilter = Control.MouseFilterEnum.Ignore;
            container.AddChild(preview);
            preview.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            var tween = preview.CreateTween();
            tween.TweenProperty(preview, "scale", Vector2.One * .85f, .12).From(Vector2.One * .45f)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
            tween.TweenInterval(.48);
            tween.TweenProperty(preview, "modulate:a", 0f, .16);
            tween.TweenCallback(Callable.From(preview.QueueFree));
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(preview)) preview!.QueueFree();
            Log.Warn($"[TrainerMod] command preview unavailable: {e.Message}", 2);
        }
    }

    private static void NotifyTargeting(Control widget, bool hovered)
    {
        try
        {
            var manager = NTargetManager.Instance;
            if (manager == null) return;

            var card = Patches.CommandTargeting.DraggedCard;
            if (card != null && TrainerCommandCard.UsesSlotDrop(card) && Patches.CommandTargeting.IsMousePlay(card))
            {
                HighlightDrop(Patches.CommandTargeting.DropTarget(card));
                return;
            }
            bool dragging = manager.IsInSelection && TrainerCard.CanTargetBeasts(card);

            SetHighlight(widget, hovered && dragging);

            if (hovered)
            {
                if (dragging)
                {
                    manager.OnNodeHovered(widget);
                    HoveredWidget = widget;
                    Log.Info("[TrainerMod] slot mouse-enter → OnNodeHovered", 2);
                }
                return;
            }

            if (Patches.TargetHoverPollPatch.Current(manager) == widget) manager.OnNodeUnhovered(widget);
            if (HoveredWidget == widget) HoveredWidget = null;
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] target manager bridge failed: {e.Message}", 2);
        }
    }

    private static void SetHighlight(Control widget, bool on)
    {
        if (!Highlights.TryGetValue(widget, out var rects)) return;

        foreach (var rect in rects)
        {
            if (GodotObject.IsInstanceValid(rect) && rect.Visible != on) rect.Visible = on;
        }
    }

    // ───────────────────────── 虚线框贴图（原 BuildDashedFrame） ─────────────────────────

    private static Texture2D? BuildDashedFrame()
    {
        try
        {
            int width = (int)SlotWidth;
            int height = (int)SlotHeight;

            var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
            image.Fill(Colors.Transparent);

            var color = new Color(0.94f, 0.94f, 0.94f, 0.6f);
            var outline = RoundedRectOutline(1.5f, 1.5f, width - 1.5f, height - 1.5f, 7f);

            const float dashLength = 9f;
            const float dashVisible = 5f;
            float travelled = 0f;

            for (int i = 1; i < outline.Count; i++)
            {
                travelled += outline[i - 1].DistanceTo(outline[i]);
                if (travelled % dashLength > dashVisible) continue;

                var p = outline[i];
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int x = (int)MathF.Round(p.X) + dx;
                        int y = (int)MathF.Round(p.Y) + dy;
                        if (x >= 0 && y >= 0 && x < width && y < height)
                        {
                            image.SetPixel(x, y, color);
                        }
                    }
                }
            }

            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to build dashed slot frame: {e.Message}", 2);
            return null;
        }
    }

    private static List<Vector2> RoundedRectOutline(float left, float top, float right, float bottom, float radius)
    {
        var points = new List<Vector2>();

        Line(new Vector2(left + radius, top), new Vector2(right - radius, top));
        Arc(new Vector2(right - radius, top + radius), -90f, 0f);
        Line(new Vector2(right, top + radius), new Vector2(right, bottom - radius));
        Arc(new Vector2(right - radius, bottom - radius), 0f, 90f);
        Line(new Vector2(right - radius, bottom), new Vector2(left + radius, bottom));
        Arc(new Vector2(left + radius, bottom - radius), 90f, 180f);
        Line(new Vector2(left, bottom - radius), new Vector2(left, top + radius));
        Arc(new Vector2(left + radius, top + radius), 180f, 270f);

        return points;

        void Arc(Vector2 center, float fromDeg, float toDeg)
        {
            float arcLength = MathF.PI * radius * MathF.Abs(toDeg - fromDeg) / 180f;
            int steps = Math.Max(2, (int)MathF.Round(arcLength));
            for (int i = 0; i <= steps; i++)
            {
                float rad = Mathf.DegToRad(Mathf.Lerp(fromDeg, toDeg, (float)i / steps));
                points.Add(center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius);
            }
        }

        void Line(Vector2 from, Vector2 to)
        {
            int steps = Math.Max(1, (int)MathF.Round(from.DistanceTo(to)));
            for (int i = 0; i <= steps; i++)
            {
                points.Add(from.Lerp(to, (float)i / steps));
            }
        }
    }
}
