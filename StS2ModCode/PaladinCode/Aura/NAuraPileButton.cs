using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环牌堆小球（左侧、与消耗堆同一水平带）。
///
/// 外观直接照抄本体消耗堆小球：运行时加载 `exhaust_pile.png` 和同款字体，
/// 不新增卡图/图标。点击打开本体的 <see cref="NCardPileScreen"/>（传入自定义牌堆），
/// 每张光环的剩余回合数由 <see cref="AuraPileScreenPatch"/> 追加到卡面描述里。
///
/// 注意：本体 <see cref="NButton"/> 的 `_Ready` 会拒绝子类，必须自己覆写 `_Ready`
/// 并调用 `ConnectSignals()`（见项目记忆 `sts2mod-hover-tips`）。
/// </summary>
public sealed partial class NAuraPileButton : NButton
{
    private const string ExhaustIconPath = "res://images/packed/combat_ui/exhaust_pile.png";
    private const string CountFontPath = "res://themes/kreon_regular_glyph_space_one.tres";

    /// <summary>每位玩家自己的光环球（只在本地战斗 UI 里）。</summary>
    private static readonly Dictionary<Player, NAuraPileButton> Orbs = [];

    private Player? _player;
    private CardPile? _pile;
    private TextureRect _icon = null!;
    private MegaLabel _count = null!;
    private int _currentCount;
    private Tween? _bumpTween;
    private bool _built;

    /// <summary>
    /// 牌飞向的位置（全局坐标，光环球中心）。UI 不存在时返回 null，
    /// 由 <see cref="AuraPile.GetTargetPosition"/> 用视口尺寸兜底。
    /// </summary>
    public static Vector2? OrbPosition(Player? player)
    {
        if (player == null) return null;
        if (!Orbs.TryGetValue(player, out NAuraPileButton? orb)) return null;
        if (!GodotObject.IsInstanceValid(orb)) return null;
        return orb.GlobalPosition + orb.Size * 0.5f;
    }

    public override void _Ready() => EnsureBuilt();

    /// <summary>
    /// 构建小球外观并接好点击信号（幂等）。
    ///
    /// 单独抽出来是因为**不能假设 Godot 一定会调到 <c>_Ready</c>**：本类是代码 `new` 出来的
    /// 自定义脚本节点。若宿主环境没有把本程序集的脚本类注册给 Godot（游戏本体只注册它自己的
    /// 主程序集，BaseLib 只注册它自己），原生侧可能只得到一个没有脚本的节点，`_Ready` 就永远
    /// 不会触发——小球"消失"。<see cref="AuraPileOrbAttachPatch"/> 挂上节点后会直接再调一次
    /// 本方法兜底。
    /// </summary>
    public void EnsureBuilt()
    {
        if (_built) return;
        _built = true;

        // NButton._Ready 对子类直接抛异常，不能调 base。
        try
        {
            ConnectSignals();
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] NAuraPileButton.ConnectSignals failed: {e.Message}");
        }

        // 与消耗堆相同的 80×80 小球；左侧、与消耗堆同一水平带。
        // 消耗堆在右侧 offset (-90,-280,-10,-200)，这里镜像到左侧 (10,-280,90,-200)。
        AnchorLeft = 0f;
        AnchorRight = 0f;
        AnchorTop = 1f;
        AnchorBottom = 1f;
        OffsetLeft = 10f;
        OffsetRight = 90f;
        OffsetTop = -280f;
        OffsetBottom = -200f;
        CustomMinimumSize = new Vector2(80f, 80f);
        Size = new Vector2(80f, 80f);
        PivotOffset = new Vector2(40f, 40f);
        MouseFilter = MouseFilterEnum.Stop;

        BuildVisuals();
        Visible = false;
        Disable();
    }

    /// <summary>当前绑定的光环堆张数（未绑定时 -1），供日志/诊断用。</summary>
    public int PileCardCount => _pile?.Cards.Count ?? -1;

    private void BuildVisuals()
    {
        _icon = new TextureRect
        {
            Name = "Icon",
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        _icon.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_icon);

        var countContainer = new Control
        {
            Name = "CountContainer",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        countContainer.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(countContainer);

        _count = new MegaLabel
        {
            Name = "Count",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MinFontSize = 20,
            MaxFontSize = 32,
        };
        _count.AnchorLeft = 0.5f;
        _count.AnchorTop = 0.5f;
        _count.AnchorRight = 0.5f;
        _count.AnchorBottom = 0.5f;
        _count.OffsetLeft = -19f;
        _count.OffsetTop = -48f;
        _count.OffsetRight = 19f;
        _count.OffsetBottom = 52f;
        // 与金色球配套的数字颜色：暖金，描边保持深棕。
        _count.AddThemeColorOverride("font_color", new Color(1f, 0.901961f, 0.560784f));
        _count.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.12549f));
        _count.AddThemeColorOverride("font_outline_color", new Color(0.203922f, 0.121569f, 0.184314f));
        _count.AddThemeConstantOverride("shadow_offset_x", 4);
        _count.AddThemeConstantOverride("shadow_offset_y", 3);
        _count.AddThemeConstantOverride("outline_size", 12);
        _count.AddThemeFontSizeOverride("font_size", 32);

        // MegaLabel 在 _Ready（即 AddChild 那一刻）会断言必须已有 font override，
        // 否则抛 InvalidOperationException 并跳过字体替换/自适应字号初始化。
        // 所以字体覆盖必须在加入场景树之前设好，不能等 LoadExhaustLook。
        _count.AddThemeFontOverride("font", LoadCountFont());

        countContainer.AddChild(_count);

        LoadExhaustLook();
    }

    /// <summary>
    /// 数量标签用的字体。优先用消耗堆同款 Kreon；资源缺失时退回引擎默认字体，
    /// 保证 MegaLabel 永远拿得到 font override（没有 override 会直接抛异常）。
    /// </summary>
    private static Font LoadCountFont()
    {
        if (ResourceLoader.Exists(CountFontPath))
        {
            Font? font = ResourceLoader.Load<Font>(CountFontPath);
            if (font != null) return font;
        }

        return ThemeDB.FallbackFont;
    }

    private void LoadExhaustLook()
    {
        Texture2D? source = null;

        if (ResourceLoader.Exists(ExhaustIconPath))
        {
            source = ResourceLoader.Load<Texture2D>(ExhaustIconPath);
        }

        // 某些版本/资源路径变动时，直接借用同屏消耗堆的贴图。
        if (source == null && GetParent() is NCombatPilesContainer container)
        {
            source = container.ExhaustPile?.GetNodeOrNull<TextureRect>("Icon")?.Texture;
        }

        if (source == null) return;

        // 消耗堆的球是紫灰色；光环走圣光/金色主题 → 把贴图按亮度重新映射成金色，
        // 保留原本的立体刻面与高光。着色失败（压缩格式读不出像素等）就退回暖色 Modulate。
        Texture2D? golden = GoldenIcon ?? MakeGolden(source);
        if (golden != null)
        {
            GoldenIcon = golden;
            _icon.Texture = golden;
        }
        else
        {
            _icon.Texture = source;
            _icon.Modulate = new Color(1f, 0.86f, 0.55f);
        }
    }

    /// <summary>整局共享一张运行时生成的金色球贴图（各玩家各一颗球，但贴图一样）。</summary>
    private static Texture2D? GoldenIcon;

    private const string GoldFailLog = "光环球贴图着色失败，使用原贴图";

    private static readonly Color GoldDark = new(0.36f, 0.24f, 0.05f);
    private static readonly Color GoldLight = new(1f, 0.95f, 0.78f);

    /// <summary>把任意球贴图按亮度重映射成金色（暗部→暗金、亮部→近白高光）。</summary>
    private static Texture2D? MakeGolden(Texture2D source)
    {
        try
        {
            Image image = source.GetImage();
            if (image == null) return null;

            if (image.IsCompressed()) image.Decompress();
            image.Convert(Image.Format.Rgba8);

            int width = image.GetWidth();
            int height = image.GetHeight();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color pixel = image.GetPixel(x, y);
                    if (pixel.A <= 0.001f) continue;

                    float luminance = pixel.R * 0.2126f + pixel.G * 0.7152f + pixel.B * 0.0722f;
                    // 抬一点亮度、再压一点对比，让暗刻面不至于发黑。
                    float t = Mathf.Clamp(Mathf.Pow(luminance, 0.85f) * 1.15f, 0f, 1f);
                    Color gold = GoldDark.Lerp(GoldLight, t);
                    image.SetPixel(x, y, new Color(gold.R, gold.G, gold.B, pixel.A));
                }
            }

            return ImageTexture.CreateFromImage(image);
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] {GoldFailLog}: {e.Message}");
            return null;
        }
    }

    public void Initialize(Player player)
    {
        if (_pile != null)
        {
            _pile.ContentsChanged -= OnContentsChanged;
            _pile.CardAddFinished -= OnCardAddFinished;
        }

        _player = player;
        _pile = AuraPile.Aura.GetPile(player);
        _pile.ContentsChanged += OnContentsChanged;
        _pile.CardAddFinished += OnCardAddFinished;
        Orbs[player] = this;
        RefreshCount(animate: false);
    }

    // 数量/可见性走 ContentsChanged：它在 AddInternal/RemoveInternal 里同步触发；
    // CardAddFinished 要等飞行动画落地（skipVisuals 时甚至不触发），只用来做 bump。
    private void OnContentsChanged() => RefreshCount(animate: false);

    private void OnCardAddFinished() => RefreshCount(animate: true);

    private void RefreshCount(bool animate)
    {
        if (_pile == null) return;

        _currentCount = _pile.Cards.Count;
        _count.SetTextAutoSize(_currentCount.ToString());

        // 一旦出现过就保持可见（和消耗堆一样只显示一次入场），
        // 避免「替换光环」时旧牌移除→0→新牌加入造成的闪烁；0 层时可点开空堆提示。
        if (_currentCount > 0 && !Visible)
        {
            Visible = true;
            MainFile.Logger.Info($"[{MainFile.ModId}] 光环球显示（{_currentCount} 张）");
        }

        if (Visible)
        {
            Enable();
        }
        else
        {
            Disable();
        }

        if (!animate || _currentCount <= 0) return;

        _bumpTween?.Kill();
        _bumpTween = CreateTween().SetParallel();
        _icon.Scale = Godot.Vector2.One * 1.25f;
        _count.Scale = Godot.Vector2.One * 1.25f;
        _count.PivotOffset = _count.Size * 0.5f;
        _bumpTween.TweenProperty(_icon, "scale", Godot.Vector2.One, 0.5)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        _bumpTween.TweenProperty(_count, "scale", Godot.Vector2.One, 0.5)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
    }

    protected override void OnRelease()
    {
        if (_pile == null || _player == null || !CombatManager.Instance.IsInProgress)
        {
            return;
        }

        if (NTargetManager.Instance.IsInSelection)
        {
            NTargetManager.Instance.CancelTargeting();
        }

        if (_pile.IsEmpty)
        {
            NCapstoneContainer? capstone = NCapstoneContainer.Instance;
            if (capstone != null && capstone.InUse)
            {
                capstone.Close();
            }

            if (NCombatRoom.Instance != null)
            {
                NThoughtBubbleVfx? bubble = NThoughtBubbleVfx.Create(
                    new LocString("aura_ui", "AURA_PILE.empty").GetFormattedText(),
                    _player.Creature,
                    2.0);
                if (bubble != null)
                {
                    NCombatRoom.Instance.CombatVfxContainer.AddChildSafely(bubble);
                }
            }
            return;
        }

        if (NCapstoneContainer.Instance?.CurrentCapstoneScreen is NCardPileScreen screen
            && screen.Pile == _pile)
        {
            NCapstoneContainer.Instance.Close();
            return;
        }

        NCardPileScreen.ShowScreen(_pile, []);
    }

    protected override void OnFocus()
    {
        if (_pile == null) return;

        var tip = new HoverTip(
            new LocString("aura_ui", "AURA_PILE.title"),
            new LocString("aura_ui", "AURA_PILE.description"));
        NHoverTipSet? set = NHoverTipSet.CreateAndShow(this, tip);
        if (set != null)
        {
            // 默认锚点在 (0,0)，会跑到屏幕左上角；放在光环球右侧，
            // y 偏移照消耗堆 hover 的 -125。
            set.GlobalPosition = GlobalPosition + new Vector2(90f, -125f);
        }
    }

    protected override void OnUnfocus()
    {
        NHoverTipSet.Remove(this);
        _bumpTween?.Kill();
        _icon.Scale = Godot.Vector2.One;
        _count.Scale = Godot.Vector2.One;
    }

    /// <summary>战斗结束/容器 AnimOut 时隐藏。</summary>
    public void AnimOut()
    {
        Visible = false;
        Disable();
    }

    public override void _ExitTree()
    {
        if (_pile != null)
        {
            _pile.ContentsChanged -= OnContentsChanged;
            _pile.CardAddFinished -= OnCardAddFinished;
        }

        if (_player != null && Orbs.TryGetValue(_player, out NAuraPileButton? current) && current == this)
        {
            Orbs.Remove(_player);
        }

        NHoverTipSet.Remove(this);
        _bumpTween?.Kill();
        base._ExitTree();
    }
}
