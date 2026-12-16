using BaseLib.Utils;                                   // TransferAllNodes 扩展
using Godot;
using MegaCrit.Sts2.Core.Helpers;                      // SceneHelper
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;       // NSettingsTickbox
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Config;

/// <summary>
/// 「允许该角色」的勾选框 —— 挂在**运行时动态生成**的配置行上（每个已安装角色一行）。
///
/// 为什么不能直接用 BaseLib 的 <c>NConfigTickbox</c>：它 `Initialize(ModConfig, PropertyInfo)` 绑死在
/// 一个**静态属性**上（`_property.GetValue(null)`），而角色列表是运行时的、不可能每人一个属性。
/// 所以照它的三行关键写法自建一个，值直接读写 <see cref="StealFilter"/>：
///  · 构造里 `TransferAllNodes(SceneHelper.GetScenePath("screens/settings_tickbox"))` 套本体皮肤；
///  · `_Ready` 里**必须自己调 `ConnectSignals()`** —— 本体 `NClickableControl` 没有 `_Ready`，
///    漏了会静默不响应点击（本工程在自定义 hover 控件上踩过同一个坑）；
///  · 覆写 `OnTick` / `OnUntick` 落值。
/// </summary>
public partial class NStealSourceTickbox : NSettingsTickbox
{
    /// <summary>本行负责的角色 entry（= 配置里那个逗号分隔串中的一项）。</summary>
    private string _entry = "";

    /// <summary>Godot 反射建节点用；行由 <see cref="ThiefConfig.SetupConfigUI"/> 用带参构造建。</summary>
    public NStealSourceTickbox()
    {
        SetCustomMinimumSize(new Vector2(324, 64));
        SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        SizeFlagsVertical = SizeFlags.Fill;
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Pass;

        this.TransferAllNodes(SceneHelper.GetScenePath("screens/settings_tickbox"));
    }

    public NStealSourceTickbox(string entry)
        : this()
    {
        _entry = entry;
    }

    public override void _Ready()
    {
        ConnectSignals();
        RefreshFromConfig();

        //同页其它行改动（含"恢复默认"）时同步刷新；收树时退订（照 NConfigTickbox 的写法）。
        StealFilter.Changed += RefreshFromConfig;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        StealFilter.Changed -= RefreshFromConfig;
    }

    /// <summary>勾上 = 允许盗贼取用这个角色的卡牌。</summary>
    protected override void OnTick() => SetAllowed(true);

    /// <summary>取消勾选 = 把该角色从盗贼的一切跨颜色来源里屏蔽掉。</summary>
    protected override void OnUntick() => SetAllowed(false);

    private void SetAllowed(bool allowed)
    {
        if (_entry.Length == 0) return;

        StealFilter.SetLocalEntryAllowed(_entry, allowed);
        IsTicked = allowed;   //点了就立即反馈（不等配置事件绕一圈）
    }

    private void RefreshFromConfig()
    {
        if (_entry.Length == 0 || !IsInsideTree()) return;

        IsTicked = !StealFilter.LocalEntries.Contains(_entry);
    }
}
