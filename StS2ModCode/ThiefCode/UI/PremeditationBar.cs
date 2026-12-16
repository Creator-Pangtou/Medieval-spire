using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.UI;

/// <summary>
/// 角色**头顶**的预谋分段槽：格子总数 = 预谋上限，亮起的格数 = 当前值。
///
/// ## 挂载层：`NCreature`（**不是** `%Visuals`，也不是 `NCreatureVisuals`）
///   · `%Visuals` —— ❌ `SurroundedPower` 转身时翻的就是它的 `Scale.X`，格子顺序会跟着镜像。
///   · `NCreatureVisuals` —— ⚠️ 免疫转身，但 `NCreature.AnimShake` 改的是**它的 `Position`**，
///     受击时槽会跟着晃。
///   · **`NCreature`** —— ✅ 两者都免疫；本体自己的 `NOrbManager` 也是挂在这一层。
///
/// ## 定位：只读 `%Bounds` 的**局部坐标**
/// `%Bounds` 的 `Position = (-w/2, -h)`、`Size = (w, h)`，所以顶边中点就是
/// `(Position.X + Size.X/2, Position.Y)`。取局部坐标（不取 GlobalPosition）意味着
/// 受击抖动时槽纹丝不动。盗贼实测量到 `Bounds ≈ (237, 275)` → 头顶 ≈ −275。
///
/// ⚠️ **只读 `%Bounds`，绝不改它** —— 血条宽度 = `Bounds.Size.X`（详见 Thief.cs 的注释）。
///
/// ## 绘制与输入
/// 覆写 `_Draw()` 直接画矩形，**不建任何子节点、不需要美术资源**。
///
/// 基类取 **`NClickableControl`**（本体 `NOrb`＝充能球位用的是同一个）—— 图的就是它把
/// "鼠标进/出"翻译成 `OnFocus`/`OnUnfocus` 的那套现成逻辑（用户点名要"和充能球位一样"的 hover）。
/// 但只有 hover：`FocusMode` 保持 `None`（不参与键盘/手柄焦点链）、
/// `OnPress`/`OnRelease` 不覆写（点了没反应），所以除了"鼠标移上去弹提示"没有任何交互副作用。
///
/// 命中区 = 绘制内容 **四周各留一圈 Pad**（9px 高的格子直接当靶子太细）——
/// 位置在 `%Bounds` 顶边**之上**，不压角色本体的点击框，不会挡住"点这个角色"或多人指向。
///
/// ## 刷新
/// 每帧比对（上限, 当前值）的缓存，变了才重算命中矩形 + `QueueRedraw()`；位置则每帧无条件重算。
/// 比订阅 power 事件稳：**上限本身也会变**（遗物/战斗内加成），订阅单一 power 覆盖不到。
/// </summary>
public partial class PremeditationBar : NClickableControl
{
    // ── 尺寸与配色（调手感改这几个常量即可）──

    /// <summary>单格高度。</summary>
    private const float SegmentHeight = 9f;

    /// <summary>格间距。</summary>
    private const float SegmentGap = 3f;

    /// <summary>单格最大宽度（格子少时不会变得很胖）。</summary>
    private const float MaxSegmentWidth = 26f;

    /// <summary>整条槽的最大总宽 —— 格子多时**等比变窄**来适配它（用户选的方案）。</summary>
    private const float MaxTotalWidth = 200f;

    /// <summary>槽**中心**离 `%Bounds` 顶边的距离。这个值是微调头顶位置的旋钮。</summary>
    private const float BoundsGap = 14f;

    /// <summary>命中区在绘制内容左右各外扩多少 —— 格子只有 9px 高，不留白很难悬停上去。</summary>
    private const float PadX = 8f;

    /// <summary>命中区在绘制内容上下各外扩多少（同上）。</summary>
    private const float PadY = 6f;

    /// <summary>hover 文案所在的本地化表（与 <c>PremeditationPower</c> 同表，词条也放在一起）。</summary>
    private const string LocTable = "powers";

    /// <summary>填充色 = 能量图标的主色 #f1bb60（跟手牌左边那颗能量球同色系）。</summary>
    private static readonly Color FilledColor = new(0.9451f, 0.7333f, 0.3765f);

    /// <summary>空格色 = 能量图标的暗部 #c9753d，压到 40% 不透明度当"底槽"。</summary>
    private static readonly Color EmptyColor = new(0.7882f, 0.4588f, 0.2392f, 0.4f);

    private readonly Creature _creature;
    private readonly NCreatureVisuals? _visuals;
    private Control? _bounds;

    /// <summary>上次绘制用的（上限, 当前值），用来判断要不要重画。</summary>
    private (int Max, int Current) _drawn = (-1, -1);

    public PremeditationBar(Creature creature, NCreatureVisuals? visuals)
    {
        _creature = creature;
        _visuals = visuals;
        //⚠️ **保持默认 ZIndex = 0**（本体充能球 `NOrbManager` 同样不设这个值）：
        //   它压在角色之上靠的是"**是 `NCreature` 的最后一个子节点**"（`Visuals` 被挪到 0 号），
        //   不是 z 序。设成 1 会让这条槽**盖在全屏界面之上** —— 实测：打开地图后槽还浮在
        //   羊皮纸上面（`NOverlayStack` 里那些屏都是 0 号 z 序，同一画布下比的就是这个数）。
        //   2026-10-14 作者报「预谋值条浮在地图之上」，口径参照故障机器人的充能球。
        ZIndex = 0;
    }

    /// <summary>
    /// 接信号。⚠️ **`NClickableControl` 自己没有 `_Ready`，`ConnectSignals()` 必须由子类调用**
    /// （本体 `NOrb._Ready` 第一行就是它）—— 漏了的症状是 **hover 静默失效**：
    /// 不报错、不警告，只是鼠标移上去什么都不弹。改动本类时别把这一行弄丢。
    /// </summary>
    public override void _Ready()
    {
        ConnectSignals();

        //`Pass` 而不是默认的 `Stop`：这条槽是**纯展示**的，要的只是"鼠标移上来时被通知到"。
        //`Stop` 会把点击一并吃掉 —— 命中区在 `%Bounds` 顶边之上，和角色本体的点击框
        //（自选目标、看牌堆、多人指向）有重叠的风险，一个显示件不该抢那些点击。
        //`Pass` 下 `MouseEntered/Exited` 照常触发，点击则继续传给下面的控件。
        MouseFilter = MouseFilterEnum.Pass;

        //不参与键盘/手柄的焦点链（充能球位参与是因为它点得动，这条槽点不动）。
        FocusMode = FocusModeEnum.None;
    }

    /// <summary>该不该显示这条槽。</summary>
    private bool ShouldShow()
    {
        if (_creature.Player is not { } player) return false;

        //盗贼（实现了 IPremeditationCharacter 的角色）**一进战斗就显示**。
        if (player.Character is IPremeditationCharacter) return true;

        //其他角色默认藏着，**打出过预谋牌之后**才显示；而且一旦显示就**本场战斗内常驻**
        //（打出一发攻击清空预谋后槽还在，只是格子全暗）。
        //判据是那个恒为 1 层的标记 power，**不是**预谋 power ——
        //层数归零的 power 会被引擎移除，拿它判断会让槽在清空后消失。
        return _creature.GetPower<PremeditationRevealPower>() is not null;
    }

    public override void _Process(double delta)
    {
        if (_creature.Player is not { } player)
        {
            return;
        }

        bool show = ShouldShow();
        if (Visible != show)
        {
            Visible = show;

            //藏起来时（离开战斗/角色被回收）把 hover 收掉，别让提示框留在屏幕上。
            //`ConnectSignals` 其实已经接了 `VisibilityChanged` → `OnUnfocus`，这是第二道保险。
            if (!show) NHoverTipSet.Remove(this);
        }

        if (!show) return;

        var now = (Max: Premeditation.Max(player), Current: Premeditation.Current(player));
        if (now != _drawn)
        {
            _drawn = now;
            ResizeHitbox(now.Max);
            QueueRedraw();
        }

        //每帧摆位：角色的尺寸/缩放变了（换形态、多人缩放等）槽要自己跟上。
        UpdateAnchor();
    }

    /// <summary>
    /// 把槽摆到角色头顶 —— 从 `%Bounds` 的**局部坐标**推导，不写死像素比例。
    ///
    /// 这样盗贼（自绘立绘，Bounds 顶 ≈ −275）与其他角色（本体 spine，≈ −280）用同一套逻辑都对。
    /// 位置也刚好落在 `%Bounds` 顶与 `%IntentPos`（盗贼 −310 / 本体 ≈ −350）之间那条空档里 ——
    /// 那是意图图标的地盘，多人模式下玩家身上也有意图容器，所以槽不能占到那儿去。
    ///
    /// 每帧读一次：角色尺寸/缩放变化时（换形态、多人缩放等）槽会自己跟上。
    /// </summary>
    private void UpdateAnchor()
    {
        if (_visuals is null || !IsInstanceValid(_visuals))
        {
            return;
        }

        //两级兜底查找：未入树时 % 唯一名可能尚未注册（Thief.cs 的 FindDirect 同款写法）。
        if (_bounds == null || !IsInstanceValid(_bounds) || !_bounds.IsInsideTree())
            _bounds = _visuals.GetNodeOrNull<Control>("%Bounds") ?? _visuals.GetNodeOrNull<Control>("Bounds");
        if (_bounds is not { } bounds) return;

        //顶边中点（局部坐标）。不取 GlobalPosition —— 受击抖动动的是 NCreatureVisuals.Position，
        //用局部坐标槽就不会跟着晃。
        float centerX = bounds.Position.X + bounds.Size.X * 0.5f;
        var anchor = new Vector2(centerX, bounds.Position.Y - BoundsGap);

        //⚠️ `Control.Position` 是**矩形左上角**（不是中心），而绘制内容四周还留着 Pad 的命中留白 ——
        //所以要减掉半个矩形，让**画出来的那条槽**（而不是矩形）居中于锚点。
        Position = anchor - Size * 0.5f;
    }

    public override void _Draw()
    {
        int max = _drawn.Max;
        int current = _drawn.Current;
        if (max <= 0) return;

        float segWidth = SegmentWidthFor(max);
        float step = segWidth + SegmentGap;

        //`Control._Draw()` 的原点是矩形**左上角**（不是中心），所以从 `(PadX, PadY)` 起画；
        //四周那圈 Pad 就是 `Resize` 给的悬停命中留白。
        float x = PadX;
        float y = PadY;

        for (int i = 0; i < max; i++)
        {
            Color color = i < current ? FilledColor : EmptyColor;
            DrawRect(new Rect2(x, y, segWidth, SegmentHeight), color, filled: true);
            x += step;
        }
    }

    // ── 尺寸 ──

    /// <summary>格子等比变窄：单格宽不超过 <see cref="MaxSegmentWidth"/>，整条不超过 <see cref="MaxTotalWidth"/>。</summary>
    private static float SegmentWidthFor(int max) => Mathf.Min(MaxSegmentWidth, MaxTotalWidth / max);

    /// <summary>整条槽的绘制宽度（不含四周留白）。</summary>
    private static float ContentWidthFor(int max)
    {
        float segWidth = SegmentWidthFor(max);
        return max * segWidth + (max - 1) * SegmentGap;
    }

    /// <summary>
    /// 按上限重算命中矩形。**只在格数变化时调** —— 每帧写 `Size` 会白触发一次 resize 通知。
    /// </summary>
    private void ResizeHitbox(int max)
    {
        Size = max <= 0
            ? Vector2.Zero
            : new Vector2(ContentWidthFor(max) + PadX * 2f, SegmentHeight + PadY * 2f);
    }

    // ── hover 提示（与本体充能球位同款：`NHoverTipSet.CreateAndShow`）──

    /// <summary>
    /// 鼠标移上来时弹提示（内容见 <see cref="BuildHoverTip"/>）。
    ///
    /// 数值**现读**（不读 `_drawn` 那份绘制缓存）：缓存是给重绘判断用的，
    /// 悬停那一刻的层数才是玩家想看的东西。
    /// </summary>
    protected override void OnFocus()
    {
        if (_creature.Player is not { } player) return;

        var tips = new IHoverTip[]
        {
            BuildHoverTip(Premeditation.Max(player), Premeditation.Current(player)),
        };

        NHoverTipSet.CreateAndShow(this, tips, HoverTip.GetHoverTipAlignment(this))?.SetFollowOwner();
    }

    /// <summary>鼠标移开时收掉提示。节点退树时 `CreateAndShow` 自己也会收（它接了 `TreeExiting`）。</summary>
    protected override void OnUnfocus() => NHoverTipSet.Remove(this);

    /// <summary>
    /// 拼 hover 文案：标题「预谋值」，正文四行（规则两条 + 当前值两条实时数据）。
    ///
    /// 为什么不直接用 <c>PremeditationPower.Description</c>：那条是**静态**的，
    /// 说得出"每点 +25%"却说不出"你现在有 3 层、也就是 +75%"——而后者才是玩家把鼠标移上来想问的。
    ///
    /// 动态值走 `LocString.Add`（SmartFormat 占位符），所以文案本身仍在
    /// `localization/&lt;lang&gt;/powers.json` 里，见 `STS2MOD-PREMEDITATION_VALUE.description`。
    /// </summary>
    private HoverTip BuildHoverTip(int max, int current)
    {
        var description = new LocString(LocTable, "STS2MOD-PREMEDITATION_VALUE.description");
        description.Add("Current", (decimal)current);
        description.Add("Max", (decimal)max);
        description.Add("Bonus", (decimal)Premeditation.BonusPercentFor(current));

        return new HoverTip(
            new LocString(LocTable, "STS2MOD-PREMEDITATION_VALUE.title"),
            description.GetFormattedText());
    }
}
