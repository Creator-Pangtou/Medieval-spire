using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;              // NHoverTipSet
using MegaCrit.Sts2.Core.Nodes.Screens;                // NDeckViewScreen
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;      // NCapstoneContainer
using MegaCrit.Sts2.Core.Nodes.TopBar;                 // NTopBarButton
using MegaCrit.Sts2.addons.mega_text;                  // MegaLabel
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Testing;

/// <summary>
/// 【测试功能】顶边栏的「本局卡池」入口按钮。
///
/// ## 皮肤与动效是**克隆**本体牌组按钮来的
/// 不自己画：构造时把本体牌组按钮（`NTopBar.Deck`）的两块子节点整棵拷过来 ——
///  · `Control`（里面是 `Icon` + 那套 hsv 着色器材质，`NTopBarButton` 的按下/悬停动效
///    就是`_hsv.SetShaderParameter("v", …)` + 图标旋转，拷来即得，一字未改）；
///  · `DeckCardCount`（右上角的数字标签）。
/// 唯一的改动是**配色**：拷来的图标会被逐像素重映射成**黑金**（白→黑、红花纹→金，见
/// <see cref="PaintBlackGold"/>），这样它跟旁边原色的牌组按钮一眼能分开（早先加过一个「池」角标，
/// 有了配色区分之后去掉了）。
/// 基类用 <see cref="NTopBarButton"/>（不是 `NButton`）：那套动效就写在它身上。
///
/// ## 点击行为照牌组按钮
/// 开着就关、关着就开（`NCapstoneContainer.Close()` / 打开），`IsOpen()` 反映"我打开的那块面板"
/// （不是"当前有没有牌组界面"——玩家自己按热键看牌组时这个按钮不该是按下态）。
/// 打开的面板见 <see cref="PoolViewMode"/>：**就是牌组界面本身**，只是牌表换成本局抽到的外来牌。
///
/// ⚠️ 热键刻意清空（不继承牌组按钮的"查看牌组"热键）：两个按钮抢同一个热键会互相触发。
/// ⚠️ 与 <see cref="CrossPoolInjection"/> 同属一块【测试功能】，删除 `ThiefCode/Testing/` 即彻底移除。
/// </summary>
public sealed partial class TopBarPoolViewButton : NTopBarButton
{
    private readonly Player _me;
    private MegaLabel? _countLabel;
    private NDeckViewScreen? _opened;

    /// <param name="me">本局玩家（用来取解锁状态与卡池，见 <see cref="PoolViewMode"/>）。</param>
    /// <param name="template">本体牌组按钮：皮肤与动效都从它身上克隆。</param>
    public TopBarPoolViewButton(Player me, NTopBarButton template)
    {
        _me = me;
        Name = "PoolViewButton";
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;

        //皮肤：整棵拷过来（含着色器材质，所以动效天然一致）。
        if (template.GetNodeOrNull<Control>("Control")?.Duplicate() is Control chrome)
        {
            AddChild(chrome);
            PaintBlackGold(chrome);

            //尺寸：**必须从克隆来的图标取**（场景里是 72×72）。
            //⚠️ 别用牌组按钮自己的 `CustomMinimumSize` —— 它场景里写的是 `(72, 0)`（高度靠子节点撑），
            //   照抄会得到一个 **0 高**的按钮：看不见、也点不到（2026-10-08 作者反馈的两条症状）。
            if (chrome.GetNodeOrNull<Control>("Icon")?.CustomMinimumSize is { } iconMin
                && (iconMin.X > 0f || iconMin.Y > 0f))
            {
                CustomMinimumSize = iconMin;
            }
        }
        else
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】卡池按钮：没能从牌组按钮拷到皮肤，按钮会是个空壳。");
        }

        //右上角的数字标签（照牌组按钮那份拷）。
        if (template.GetNodeOrNull<MegaLabel>("DeckCardCount")?.Duplicate() is MegaLabel count)
        {
            _countLabel = count;
            AddChild(count);
        }
    }

    /// <summary>
    /// 给拷来的牌组图标换上"黑金"材质（作者 2026-10-08 定稿口径：原图里**白色的部分换成黑色、
    /// 红色花纹换成金色**）。
    ///
    /// ## 为什么是自写着色器，而不是改本体的 hsv 参数、也不是逐像素改贴图
    ///  · 本体那个 `hsv.gdshader` 只能做**全局**变换：白色没有色度（旋转/加饱和动不了它），
    ///    明度又是乘同一个系数 —— 做不到"白变黑的同时红变金"（黑要 ×0、金要 ×1 以上，互相矛盾）；
    ///  · 逐像素改贴图（读 `GetImage()` → 改 → 造新 `ImageTexture`）**在真机上翻过车**
    ///    （2026-10-08 作者反馈"卡池图标消失了"：取到的图像/格式在实机里不如预期，
    ///    最后交出一张全透明的图）。所以整条路弃掉，改成**在 GPU 上算**：
    ///    不碰贴图、不看格式，只有一段算术，不可能把图搞没。
    ///
    /// ## 与动效的接口
    /// `NTopBarButton` 的按下/悬停动效是**往 `_icon.Material` 的 `v` 上写值**的
    /// （按下压到 0.4、悬停提到 1.1 —— 见本体 `AnimPressDown`/`OnFocus`）。
    /// 我们换成自己的材质，所以：
    ///  · 材质要**在 `_Ready` 之前**挂好（基类在 `_Ready` 里才去抓 `_icon.Material`）；
    ///  · 自己的着色器必须自己把 `v` 用起来（`res://StS2Mod/shaders/black_gold.gdshader` 里做了），
    ///    否则按下/悬停就没有反馈。
    ///
    /// 顺带：本体那三个顶栏按钮**共享同一份** hsv 材质（场景里没写 `resource_local_to_scene`），
    /// 换自己的材质之后我们跟它们彻底解耦 —— 改自己的颜色不会波及牌组按钮。
    /// </summary>
    private static void PaintBlackGold(Control chrome)
    {
        if (chrome.GetNodeOrNull<TextureRect>("Icon") is not { } icon)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】卡池按钮：皮肤里找不到 Icon 节点，图标保持原样。");
            return;
        }

        Shader? shader = GD.Load<Shader>("res://StS2Mod/shaders/black_gold.gdshader");
        if (shader is null)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】卡池按钮：黑金着色器没加载到，图标保持原样。");
            return;
        }

        icon.Material = new ShaderMaterial { Shader = shader };
    }

    /// <summary>
    /// ⚠️ 这里**不**调 `base._Ready()` 之外的东西：`NTopBarButton._Ready()` 会
    /// `ConnectSignals()` 并抓住 `Control/Icon` 的着色器材质（上面已经拷好了）。
    /// </summary>
    public override void _Ready()
    {
        base._Ready();
        RefreshCount();

        //自诊断：布局要等一帧才算完，所以延后一拍把最终尺寸/位置打进日志。
        //（作者 2026-10-08 报过"图标消失 / 点到别处"，日志里这几个数一看就知道是不是尺寸塌了。）
        Callable.From(LogLayout).CallDeferred();
    }

    /// <summary>把按钮的最终几何信息写进日志（排查用，见 <see cref="_Ready"/>）。</summary>
    private void LogLayout()
    {
        try
        {
            Vector2 iconSize = GetNodeOrNull<Control>("Control/Icon")?.Size ?? Vector2.Zero;
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 【测试】卡池按钮布局：pos={Position} size={Size} " +
                $"min={CustomMinimumSize} icon={iconSize} visible={IsVisibleInTree()}");
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】卡池按钮：布局日志失败: {e.Message}");
        }
    }

    protected override string[] Hotkeys => [];

    protected override bool IsOpen()
        => PoolViewMode.Active
           && NCapstoneContainer.Instance?.CurrentCapstoneScreen is NDeckViewScreen;

    protected override void OnRelease()
    {
        base.OnRelease();   // 原版的收起/回落动效

        if (IsOpen())
        {
            NCapstoneContainer.Instance?.Close();
            PoolViewMode.Leave();
            UpdateScreenOpen();
            return;
        }

        RefreshCount();
        PoolViewMode.Enter();
        _opened = NDeckViewScreen.ShowScreen(_me);
        UpdateScreenOpen();
    }

    protected override void OnFocus()
    {
        base.OnFocus();   // 原版的图标着色动效

        //hover 正文走单独的 `.hover` 键（panel 底部那行用的是 `.description`，两处口径不同：
        //鼠标悬停要讲清"这套牌从哪来、能去哪遇到"，面板底部只要一行短说明）。
        LocString title = new(PoolViewMode.LocTable, PoolViewMode.LocKey + ".title");
        LocString desc = new(PoolViewMode.LocTable, PoolViewMode.LocKey + ".hover");
        if (!title.Exists() || !desc.Exists()) return;

        NHoverTipSet.Remove(this);
        if (NHoverTipSet.CreateAndShow(this, new IHoverTip[] { new HoverTip(title, desc) }) is { } tip)
        {
            tip.SetGlobalPosition(GlobalPosition + new Vector2(Size.X - tip.Size.X, Size.Y + 20f));
        }
    }

    protected override void OnUnfocus()
    {
        base.OnUnfocus();
        NHoverTipSet.Remove(this);
    }

    /// <summary>角标数字 = 本局注入的牌数（读 <see cref="CrossPoolInjection"/> 里那一批）。</summary>
    private void RefreshCount()
    {
        if (_countLabel is null) return;

        try
        {
            int count = CrossPoolInjection.Extras(
                _me.UnlockState, _me.RunState.CardMultiplayerConstraint).Count;
            _countLabel.SetTextAutoSize(count.ToString());
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】卡池按钮：取数量失败: {e.Message}");
        }
    }
}
