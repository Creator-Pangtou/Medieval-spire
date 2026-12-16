using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions; // NScrollbar

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 游戏原生 NScrollbar（金色菱形把手 + 青绿轨道）的复用接线：
/// ScrollContainer 保持 Auto/自带条可见（滚轮需要），但视觉完全透明；
/// 范围或数值变化时把内置条的 Min/Max/Page/Value 同步到 NScrollbar，拖动 NScrollbar 时反向写回。
/// </summary>
internal static partial class NativeScrollbarHelper
{
    public static NScrollbar? CreateBar()
    {
        try
        {
            PackedScene? scene = ResourceLoader.Load<PackedScene>("res://scenes/ui/scrollbar.tscn");
            if (scene?.Instantiate<NScrollbar>() is not { } bar)
                return null;
            bar.CustomMinimumSize = new Vector2(48, 0);
            bar.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            bar.MouseFilter = Control.MouseFilterEnum.Stop;
            return bar;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 原生滚动条加载失败: {e.Message}");
            return null;
        }
    }

    public static void HideBuiltIn(ScrollContainer scroll)
    {
        ScrollBar builtIn = scroll.GetVScrollBar();
        builtIn.Modulate = new Color(1f, 1f, 1f, 0f);
        builtIn.MouseFilter = Control.MouseFilterEnum.Ignore;
        builtIn.CustomMinimumSize = Vector2.Zero;
    }

    public static void Attach(Node owner, ScrollContainer scroll, NScrollbar? bar)
    {
        if (bar == null)
            return;
        NativeScrollSync sync = new(scroll, bar);
        owner.AddChild(sync);
    }

    private sealed partial class NativeScrollSync : Node
    {
        private readonly ScrollContainer _scroll;
        private readonly NScrollbar _bar;

        public bool Syncing { get; private set; }

        public NativeScrollSync(ScrollContainer scroll, NScrollbar bar)
        {
            _scroll = scroll;
            _bar = bar;
            Name = "NativeScrollSync";
        }

        public override void _EnterTree()
        {
            var source = _scroll.GetVScrollBar();
            source.Changed += Sync;
            source.ValueChanged += OnScrolled;
            _bar.ValueChanged += OnDragged;
            Sync();
        }

        public override void _ExitTree()
        {
            if (GodotObject.IsInstanceValid(_scroll))
            {
                var source = _scroll.GetVScrollBar();
                source.Changed -= Sync;
                source.ValueChanged -= OnScrolled;
            }
            if (GodotObject.IsInstanceValid(_bar)) _bar.ValueChanged -= OnDragged;
        }

        private void OnDragged(double value)
        {
            if (!Syncing) _scroll.GetVScrollBar().Value = value;
        }

        private void OnScrolled(double _) => Sync();

        private void Sync()
        {
            if (!GodotObject.IsInstanceValid(_scroll) || !GodotObject.IsInstanceValid(_bar))
                return;

            ScrollBar builtIn = _scroll.GetVScrollBar();
            //Value 是滚动偏移（0..MaxValue-Page）；NScrollbar 的把手按 Value/MaxValue 定位，
            //所以 MaxValue 必须传最大偏移量，否则到底时把手只走到一半。
            double maxOffset = Math.Max(0.0, builtIn.MaxValue - builtIn.Page);
            bool overflow = maxOffset > 0.5;
            _bar.Visible = overflow;
            if (!overflow)
                return;

            Syncing = true;
            try
            {
                _bar.MinValue = 0.0;
                _bar.MaxValue = maxOffset;
                _bar.Page = 0.0;
                _bar.SetValueWithoutAnimation(builtIn.Value);
            }
            finally { Syncing = false; }
        }
    }
}
