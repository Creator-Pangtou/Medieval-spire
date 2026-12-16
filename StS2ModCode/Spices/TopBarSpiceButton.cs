using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models; // RelicModel / ModelId
using MegaCrit.Sts2.Core.Nodes.GodotExtensions; // NButton / ConnectSignals
using MegaCrit.Sts2.Core.Nodes.HoverTips; // NHoverTipSet
using MegaCrit.Sts2.Core.Nodes.Screens.Map; // NMapScreen
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays; // NOverlayStack（host 回退）

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 顶栏"香料包"入口按钮（NButton 纯代码子类，无 tscn）。
/// 点击 Push 本局香料收藏只读查看器。随 NRun 整树销毁，无需手动清理。
/// </summary>
public sealed partial class TopBarSpiceButton : NButton
{
    private readonly Player _me;
    private SpiceCollectionViewerScreen? _viewer;

    public TopBarSpiceButton(Player me)
    {
        _me = me;
        Name = "SpiceCollectionButton";
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;

        TextureRect icon = new()
        {
            Texture = GD.Load<Texture2D>($"{MainFile.ResPath}/images/spices/blend.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        icon.SetAnchorsPreset(Control.LayoutPreset.FullRect); // 占满按钮方形热区并等比居中
        AddChild(icon);
    }

    public override void _Ready()
    {
        // NButton 子类禁止 base._Ready()：手动连信号以获得点击/悬停状态机
        ConnectSignals();

        // 与地图按钮同款 hover：鼠标悬停或手柄聚焦显示"香料收藏"浮层
        MouseEntered += ShowHover;
        FocusEntered += ShowHover;
        MouseExited += HideHover;
        FocusExited += HideHover;
    }

    private void ShowHover()
    {
        LocString title = new("rest_site_ui", "SPICE_VIEWER.title");
        LocString desc = new("rest_site_ui", "SPICE_VIEWER.description");
        NHoverTipSet.Remove(this);
        if (!title.Exists() || !desc.Exists())
            return;
        NHoverTipSet? tip = NHoverTipSet.CreateAndShow(this,
            new IHoverTip[] { new HoverTip(title, desc) });
        if (tip != null)
        {
            tip.SetGlobalPosition(GlobalPosition
                + new Vector2(Size.X - tip.Size.X, Size.Y + 20f)); // 右上对齐按钮下方（地图 hover 同款布局）
        }
    }

    private void HideHover()
    {
        NHoverTipSet.Remove(this);
    }

    protected override void OnRelease()
    {
        base.OnRelease(); // 保留点击音效

        if (_viewer is { } v && GodotObject.IsInstanceValid(v) && v.IsInsideTree())
            return; // 已开着不重复开

        // 玩家锚点与香囊遗物 Owner 同侧（掉落/效果/调香都用它），防实例分裂导致只显示默认负载
        Player dataPlayer = _me.Relics.OfType<RelicModel>().FirstOrDefault(r => r is ISachetModel)?.Owner ?? _me;

        // 全局最顶挂载：host = NGlobalUi 根（NMapScreen 的父），MoveChild 到最末 → 盖住地图/暂停/弹层
        Control? host = NMapScreen.Instance?.GetParent() as Control;
        host ??= NOverlayStack.Instance?.GetParent() as Control;
        if (host == null)
            return;

        _viewer = new SpiceCollectionViewerScreen(dataPlayer);
        host.AddChild(_viewer);
        host.MoveChild(_viewer, host.GetChildCount() - 1);
    }
}
