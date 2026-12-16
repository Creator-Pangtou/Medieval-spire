using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Nodes.Vfx.Backgrounds;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.StS2ModCode.Spices.Catalog;
using MegaCrit.Sts2.addons.mega_text;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 药材图鉴（百科底部「药材图鉴」入口打开，2026-12-03 作者新增）。
///
/// **全屏**布局（照怪物图鉴，不做窗口）：
///  · 右侧 = 药材列表（图标 + 名称，可滚轮滚动）；
///  · 左侧 = 选中药材的图标/名称、效果文本，以及**怪物图鉴同款待机动画**（NCreature + SetupForBestiary）；
///  · 单怪掉落显示 1 只；遭遇掉落显示该遭遇的全部可能怪物（最多 3 只），每只下方标怪物名。
///  · Esc 或右下角「关闭」退出。
///
/// 数据：药材列表 = <see cref="SpiceDropCatalog"/> 顺序 + 兜底扫全部 <see cref="SpiceModel"/>；
/// 效果文本 = <see cref="SpiceModel.GetEffectText"/>(Mysterious)——除治愈草外两档相同，
/// 治愈草额外追加「奇异香囊变为 5 层再生」的括号说明。
/// </summary>
public sealed partial class HerbCodexScreen : Control
{
    private const string SpiceTable = "spices";

    private readonly List<HerbEntry> _entries = new();
    private readonly Dictionary<string, ModelId> _monsterIds = new(StringComparer.Ordinal);
    private readonly List<Button> _listButtons = new();

    private VBoxContainer _listBox = null!;
    private ScrollContainer _listScroll = null!;

    private TextureRect _herbIcon = null!;
    private Label _nameLabel = null!;
    private Label _bossLabel = null!;
    private VBoxContainer _effectBox = null!;
    private VBoxContainer _tipsCol = null!;
    private Control _monsterStage = null!;
    private Tween? _previewTween;
    private int _selected = -1;

    private sealed record HerbEntry(ModelId Id, SpiceModel Model, string? MonsterEntry, string? EncounterEntry);

    public override void _Ready()
    {
        Name = "HerbCodexScreen";
        //⚠️ 百科子菜单的场景根是 0 尺寸（内容靠场景内偏移摆放），FullRect 锚点会解析成 0×0，
        //界面就缩在左上角。这里照 SpiceCollectionViewerScreen 的做法：显式设成视口大小。
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Position = Vector2.Zero;
        Size = GetViewportRect().Size;
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 100;

        //全屏底色（不画窗口/面板）。
        ColorRect background = new() { Color = new Color(0.06f, 0.055f, 0.05f, 1f) };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        background.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(background);

        MarginContainer page = new();
        page.SetAnchorsPreset(LayoutPreset.FullRect);
        page.AddThemeConstantOverride("margin_left", 48);
        page.AddThemeConstantOverride("margin_right", 32);
        page.AddThemeConstantOverride("margin_top", 24);
        page.AddThemeConstantOverride("margin_bottom", 24);
        page.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(page);

        HBoxContainer columns = new() { MouseFilter = MouseFilterEnum.Ignore };
        columns.AddThemeConstantOverride("separation", 36);
        page.AddChild(columns);

        // ── 左侧：药材标题 + 效果 + 怪物待机动画 ──
        VBoxContainer left = new()
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        left.AddThemeConstantOverride("separation", 10);
        columns.AddChild(left);

        HBoxContainer titleRow = new() { MouseFilter = MouseFilterEnum.Ignore };
        titleRow.AddThemeConstantOverride("separation", 16);
        left.AddChild(titleRow);

        _herbIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(76, 76),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        titleRow.AddChild(_herbIcon);

        VBoxContainer nameBox = new()
        {
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        titleRow.AddChild(nameBox);
        _nameLabel = MakeLabel("", 30);
        nameBox.AddChild(_nameLabel);
        _bossLabel = MakeLabel(Txt(SpiceTable, "herb_codex.boss"), 17);
        _bossLabel.Modulate = new Color(0.95f, 0.8f, 0.35f);
        _bossLabel.Visible = false;
        nameBox.AddChild(_bossLabel);

        //效果 + 常驻关键词说明并排（关键词说明在详细介绍的右边）。
        HBoxContainer topBlock = new() { MouseFilter = MouseFilterEnum.Ignore };
        topBlock.AddThemeConstantOverride("separation", 18);
        left.AddChild(topBlock);

        VBoxContainer effectCol = new()
        {
            CustomMinimumSize = new Vector2(520, 0),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        effectCol.AddThemeConstantOverride("separation", 6);
        topBlock.AddChild(effectCol);
        effectCol.AddChild(SectionHeader(Txt(SpiceTable, "herb_codex.effect_header")));

        _effectBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _effectBox.AddThemeConstantOverride("separation", 4);
        effectCol.AddChild(_effectBox);

        _tipsCol = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(340, 0),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _tipsCol.AddThemeConstantOverride("separation", 8);
        topBlock.AddChild(_tipsCol);

        _monsterStage = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        left.AddChild(_monsterStage);

        // ── 右侧：药材列表 ──
        VBoxContainer right = new()
        {
            CustomMinimumSize = new Vector2(360, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        right.AddThemeConstantOverride("separation", 10);
        columns.AddChild(right);

        Label codexTitle = MakeLabel(Txt(SpiceTable, "herb_codex.title"), 28);
        codexTitle.HorizontalAlignment = HorizontalAlignment.Center;
        right.AddChild(codexTitle);

        HBoxContainer listRow = new()
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        listRow.AddThemeConstantOverride("separation", 2);
        right.AddChild(listRow);

        _listScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            //⚠️ 不能 ShowNever：Godot 的滚轮处理要求滚动条 is_visible()，隐藏后滚轮就失效。
            //保持 Auto，把自带滚动条调成全透明（仍可见→滚轮可用），外面再放原生 NScrollbar。
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            //Stop：滚轮必须落在 ScrollContainer 本身才生效（Ignore 会直接穿透，只能拖滑块）。
            MouseFilter = MouseFilterEnum.Stop,
        };
        listRow.AddChild(_listScroll);


        _listBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _listBox.AddThemeConstantOverride("separation", 4);
        _listScroll.AddChild(_listBox);

        var bar = NativeScrollbarHelper.CreateBar();
        if (bar != null)
        {
            NativeScrollbarHelper.HideBuiltIn(_listScroll);
            listRow.AddChild(bar);
            NativeScrollbarHelper.Attach(this, _listScroll, bar);
        }

        AddNativeBackButton();

        BuildEntries();
        BuildList();

        //等一帧让容器完成布局（怪物舞台尺寸才有效）再选第一项。
        TaskHelper.RunSafely(SelectFirstAfterLayout());
    }

    private async Task SelectFirstAfterLayout()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree()) return;
        if (_entries.Count > 0) Select(0);
    }

    /// <summary>
    /// 用百科自带的红色返回标（NBackButton）代替右下角关闭按钮；
    /// 按钮位置沿用本体 OnWindowChange 的原生定位（屏幕左下角）。
    /// </summary>
    private void AddNativeBackButton()
    {
        try
        {
            Control? source = GetParent()?.GetNodeOrNull<Control>("BackButton");
            if (source?.Duplicate((int)(Node.DuplicateFlags.UseInstantiation | Node.DuplicateFlags.Scripts))
                is not NBackButton back)
            {
                return;
            }

            back.Name = "HerbCodexBackButton";
            AddChild(back);
            //NBackButton._Ready 默认把自己收在隐藏位（_isEnabled=false 并 tween 到 _hidePos），
            //必须像 NSubmenu 那样 Enable() 才会动画移入并显示。
            back.Enable();
            //克隆不带信号（flags 排除了 Signals），这里只挂自己的关闭逻辑。
            back.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => Close()));
            back.GrabFocus();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴：返回按钮创建失败: {e.Message}");
        }
    }

    /// <summary>Esc 关闭（本屏是挂在百科上的最末全屏模态）。</summary>
    public override void _Input(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho())
            return;
        if (!e.IsActionPressed(MegaInput.pauseAndBack))
            return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    private void Close() => QueueFree();

    // ───────────────────────── 数据 ─────────────────────────

    private void BuildEntries()
    {
        foreach (Type t in ModelDb.AllAbstractModelSubtypes)
        {
            if (t.IsAbstract || !typeof(MonsterModel).IsAssignableFrom(t)) continue;
            ModelId id = ModelDb.GetId(t);
            _monsterIds[id.Entry] = id;
        }

        // 顺序：初始药材 → 怪物掉落（掉落表顺序）→ 遭遇掉落；再把遗漏的（未来新增）补在末尾。
        List<ModelId> ordered = new() { ModelDb.GetId<HealingHerbSpice>() };
        ordered.AddRange(SpiceDropCatalog.MonsterDropEntries.Select(kv => kv.Value));
        ordered.AddRange(SpiceDropCatalog.EncounterDropEntries.Select(kv => kv.Value));

        foreach (Type t in ModelDb.AllAbstractModelSubtypes)
        {
            if (t.IsAbstract || !typeof(SpiceModel).IsAssignableFrom(t)) continue;
            ModelId id = ModelDb.GetId(t);
            if (!ordered.Contains(id)) ordered.Add(id);
        }

        HashSet<ModelId> seen = new();
        foreach (ModelId id in ordered)
        {
            if (!seen.Add(id)) continue;
            if (ModelDb.GetByIdOrNull<SpiceModel>(id) is not { } spice) continue;
            SpiceDropCatalog.TryGetDropSource(id, out string? monster, out string? encounter);
            _entries.Add(new HerbEntry(id, spice, monster, encounter));
        }
    }

    private void BuildList()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            HerbEntry entry = _entries[i];
            Button button = new()
            {
                CustomMinimumSize = new Vector2(0, 48),
                MouseFilter = MouseFilterEnum.Stop,
            };
            button.AddThemeFontSizeOverride("font_size", 18);

            //图标 + 名称都放进按钮内部（不依赖 Button.Icon 的主题表现，保证名称前面一定看得到药材图标）。
            MarginContainer margin = new() { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 8);
            button.AddChild(margin);

            HBoxContainer content = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Begin,
            };
            content.AddThemeConstantOverride("separation", 10);
            margin.AddChild(content);

            if (SpiceModel.TryLoadIcon(entry.Id) is { } icon)
            {
                content.AddChild(new TextureRect
                {
                    Texture = icon,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(34, 34),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    MouseFilter = MouseFilterEnum.Ignore,
                });
            }

            Label nameLabel = MakeLabel(Txt(SpiceTable, entry.Model.TitleLocKey), 18);
            nameLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            content.AddChild(nameLabel);

            int index = i;
            button.Pressed += () => Select(index);
            _listBox.AddChild(button);
            _listButtons.Add(button);
        }
    }

    private void Select(int index)
    {
        if (index < 0 || index >= _entries.Count) return;
        _selected = index;
        for (int i = 0; i < _listButtons.Count; i++)
        {
            _listButtons[i].Modulate = i == index
                ? new Color(1f, 0.88f, 0.45f)
                : Colors.White;
        }

        HerbEntry entry = _entries[index];
        _herbIcon.Texture = SpiceModel.TryLoadIcon(entry.Id);
        _nameLabel.Text = Txt(SpiceTable, entry.Model.TitleLocKey);
        _bossLabel.Visible = entry.Model.IsBossSpice;

        RebuildEffect(entry);
        RebuildMonsters(entry);
    }

    // ───────────────────────── 效果 ─────────────────────────

    private void RebuildEffect(HerbEntry entry)
    {
        foreach (Node child in _effectBox.GetChildren())
        {
            _effectBox.RemoveChild(child);
            child.QueueFree();
        }

        RebuildKeywordTips(entry.Model);

        //除治愈草外所有药材两档效果相同——只显示一份；治愈草在括号里注明奇异香囊的 5 层再生。
        string effect = entry.Model.GetEffectText(SachetGrade.Mysterious);
        if (string.IsNullOrWhiteSpace(effect))
        {
            effect = entry.Model.GetEffectText(SachetGrade.Strange);
        }
        if (string.IsNullOrWhiteSpace(effect)) return;

        if (entry.Id == ModelDb.GetId<HealingHerbSpice>())
        {
            effect += Txt(SpiceTable, "healing_herb.strange_note");
        }

        MegaRichTextLabel text = new()
        {
            BbcodeEnabled = true,
            //关掉自动字号：否则 FitContent 的宽高会让它撑到 MaxFontSize（作者报字体过大）。
            AutoSizeEnabled = false,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(540, 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeFontSizeOverride("normal_font_size", 20);
        text.AddThemeFontSizeOverride("bold_font_size", 20);
        text.AddThemeFontSizeOverride("italics_font_size", 20);
        text.AddThemeFontSizeOverride("bold_italics_font_size", 20);
        _effectBox.AddChild(text);
        //必须用 MegaRichTextLabel（会安装 [gold]/[blue] 等自定义 BBCode effect）；普通 RichTextLabel 会把标签印出来。
        text.SetTextAutoSize(effect);
    }

    /// <summary>常驻显示关键词说明（在效果文字右侧），不需要鼠标悬停。</summary>
    private void RebuildKeywordTips(SpiceModel spice)
    {
        foreach (Node child in _tipsCol.GetChildren())
        {
            _tipsCol.RemoveChild(child);
            child.QueueFree();
        }

        foreach (IHoverTip hoverTip in EffectHoverTips(spice))
        {
            if (hoverTip is not HoverTip tip) continue;

            PanelContainer panel = new() { MouseFilter = MouseFilterEnum.Ignore };
            panel.AddThemeStyleboxOverride("panel", KeywordTipStyle());

            MarginContainer margin = new() { MouseFilter = MouseFilterEnum.Ignore };
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            panel.AddChild(margin);

            VBoxContainer box = new() { MouseFilter = MouseFilterEnum.Ignore };
            box.AddThemeConstantOverride("separation", 4);
            margin.AddChild(box);

            HBoxContainer head = new() { MouseFilter = MouseFilterEnum.Ignore };
            head.AddThemeConstantOverride("separation", 8);
            box.AddChild(head);

            if (tip.Icon != null)
            {
                head.AddChild(new TextureRect
                {
                    Texture = tip.Icon,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(34, 34),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    MouseFilter = MouseFilterEnum.Ignore,
                });
            }

            Label title = MakeLabel(tip.Title ?? "", 19);
            title.Modulate = new Color(0.95f, 0.82f, 0.4f);
            title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            head.AddChild(title);

            MegaRichTextLabel desc = new()
            {
                BbcodeEnabled = true,
                AutoSizeEnabled = false,
                FitContent = true,
                ScrollActive = false,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(300, 0),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            desc.AddThemeFontSizeOverride("normal_font_size", 17);
            desc.AddThemeFontSizeOverride("bold_font_size", 17);
            desc.AddThemeFontSizeOverride("italics_font_size", 17);
            desc.AddThemeFontSizeOverride("bold_italics_font_size", 17);
            box.AddChild(desc);
            desc.SetTextAutoSize(tip.Description);

            _tipsCol.AddChild(panel);
        }
    }

    /// <summary>
    /// 每种药材效果句里金标（*xx* / [gold]xx[/gold]）对应的 power 关键词。
    /// 用具体药材类型而不是解析文本，避免本地化改名后 hover 失配。
    /// </summary>
    private static IEnumerable<IHoverTip> EffectHoverTips(SpiceModel spice)
    {
        switch (spice)
        {
            case HealingHerbSpice:
                yield return HoverTipFactory.FromPower<RegenPower>();
                break;
            case InkMudSpice:
                yield return HoverTipFactory.FromPower<LubricatePower>();
                break;
            case RitualHornSpice:
                yield return HoverTipFactory.FromPower<RitualPower>();
                break;
            case KinRotSpice:
                yield return HoverTipFactory.FromPower<WeakPower>();
                break;
            case StranglerSkinSpice:
                yield return HoverTipFactory.FromPower<ConstrictPower>();
                break;
            case FlyconidSporeSpice:
                yield return HoverTipFactory.FromPower<FrailPower>();
                break;
            case LagavulinClawSpice:
                yield return HoverTipFactory.FromPower<StrengthPower>();
                yield return HoverTipFactory.FromPower<DexterityPower>();
                break;
            case SoulfishInnardsSpice:
                yield return HoverTipFactory.FromPower<IntangiblePower>();
                break;
            case SewerPearlSpice:
                yield return HoverTipFactory.FromPower<PlatingPower>();
                break;
            case RotBrainSpice:
                yield return HoverTipFactory.FromPower<DisintegrationPower>();
                break;
            case SpinyThornSpice:
                yield return HoverTipFactory.FromPower<ThornsPower>();
                break;
            case ShrinkShellSpice:
                yield return HoverTipFactory.FromPower<ShrinkPower>();
                break;
            case SeaweedSpice:
                yield return HoverTipFactory.Static(StaticHoverTip.Block);
                break;
            case ExoskeletonPlateSpice:
            {
                //本体的静态 hover 写死了「外骨骼虫…不超过9点」，与本药材 20 层不符——换成自己的说明。
                LocString desc = new(SpiceTable, "exoskeleton_plate.hover");
                desc.Add("amount", 20m);
                //用（canonical）power 构造：标题/图标/减益标记都自动带上，描述用我们改写的。
                yield return new HoverTip(ModelDb.Power<HardToKillPower>(), desc.GetFormattedText(), isSmart: false);
                break;
            }
            case MyteMouthpartSpice:
                yield return HoverTipFactory.FromPower<PoisonPower>();
                break;
            case MechaCoreSpice:
                yield return HoverTipFactory.FromPower<ArtifactPower>();
                break;

            // ============ 第二批（2026-12-03） ============
            case EffigyScytheSpice:
                yield return HoverTipFactory.FromPower<StrengthPower>();
                break;
            case PhrogParasiteSpice:
                yield return HoverTipFactory.FromPower<PlaguePower>();
                break;
            case PollutedCoralSpice:
                yield return CustomSpicePowerHover<HardenedShellPower>("polluted_coral.hover", 8m);
                break;
            case GardenFinSpice:
                yield return HoverTipFactory.Static(StaticHoverTip.Block);
                break;
            case TerrorEelEyeSpice:
                yield return CustomSpicePowerHover<ShriekPower>("terror_eel_eye.hover", 25m);
                break;
            case InfectedTetrahedronSpice:
                yield return HoverTipFactory.FromPower<TaintedPower>();
                break;
            case HiveSpice:
                yield return HoverTipFactory.FromKeyword(CardKeyword.Ethereal);
                yield return HoverTipFactory.Static(StaticHoverTip.Block);
                break;
            case HopperWingSpice:
                yield return CustomSpicePowerHover<FlutterPower>("hopper_wing.hover", 5m);
                break;
            case SiltShellSpice:
                yield return HoverTipFactory.FromPower<WeakPower>();
                break;
            case SlimeGooSpice:
                yield return HoverTipFactory.Static(StaticHoverTip.Energy);
                break;
            case CannedFogSpice:
                yield return CustomSpicePowerHover<SmoggyPower>("canned_fog.hover", 2m);
                break;
            case MawlerTailSpice:
            case FlashFruitSpice:
                yield return HoverTipFactory.FromPower<RegenPower>();
                break;
            case FlashFruitCoreSpice:
                yield return HoverTipFactory.FromPower<StrengthPower>();
                break;
            default:
                yield break;
        }
    }

    /// <summary>
    /// 用本药材自己的说明覆盖本体 power 的写死文案（层数/阈值与本体默认值不同时用）。
    /// </summary>
    private static HoverTip CustomSpicePowerHover<T>(string descKey, decimal amount) where T : PowerModel
    {
        LocString desc = new(SpiceTable, descKey);
        desc.Add("amount", amount);
        //从 power 构造：标题/图标/减益标记自动带上，只替换描述。
        return new HoverTip(ModelDb.Power<T>(), desc.GetFormattedText(), isSmart: false);
    }

    // ───────────────────────── 怪物待机动画 ─────────────────────────

    private void RebuildMonsters(HerbEntry entry)
    {
        _previewTween?.Kill();
        _previewTween = null;

        foreach (Node child in _monsterStage.GetChildren())
        {
            _monsterStage.RemoveChild(child);
            child.QueueFree();
        }

        List<(MonsterModel Monster, EncounterModel Encounter)> monsters = ResolveMonsterList(entry);
        if (monsters.Count == 0) return;

        Vector2 stage = _monsterStage.Size;
        if (stage.X < 60f || stage.Y < 60f) return;

        //帝王蟹：摔碎爪/火箭钳只是它的两只钳子，单独一半没有完整可用的骨架（直接 NCreature 看不见）。
        //作者要求用「一整个帝王蟹」展示——图鉴背景（%KaiserCrab）本身就是整只蟹（身体+双钳），
        //原版图鉴只是为了让单只钳子居中而把背景左右挪出屏幕。这里不调用 Setup（那是给半只钳子取景的），
        //保持背景默认位置，把整只蟹等比缩进舞台。
        if (monsters.Any(m => m.Encounter.Id.Entry == KaiserEncounterEntry))
        {
            Rect2 wholeCell = new(Vector2.Zero, new Vector2(stage.X, stage.Y - 34f));
            SpawnWholeKaiser(wholeCell);
            AddEncounterName(monsters[0].Encounter, stage.Y - 32f, stage.X);
            return;
        }

        int count = Math.Min(monsters.Count, 3);
        float cellW = stage.X / count;
        for (int i = 0; i < count; i++)
        {
            (MonsterModel monster, EncounterModel encounter) = monsters[i];
            Rect2 cell = new(new Vector2(i * cellW, 0f), new Vector2(cellW, stage.Y - 34f));

            SpawnIdleCreature(monster, cell);
            AddMonsterName(monster, encounter, i * cellW, stage.Y - 32f, cellW);
        }
    }

    private const string KaiserEncounterEntry = "KAISER_CRAB_BOSS";

    /// <summary>
    /// 帝王蟹专用：点亮图鉴背景里的整只蟹（<c>%KaiserCrab</c>），按骨架实际边界等比缩放、居中放进 cell。
    /// 注意不要再调用布局的 <c>Setup</c>——它会为半只钳子创建 NCreature 并把背景挪去取景。
    /// </summary>
    private void SpawnWholeKaiser(Rect2 cell)
    {
        try
        {
            NBestiaryLayoutKaiserCrab? layout = NBestiaryLayoutKaiserCrab.Create();
            if (layout == null) return;

            Control clip = new()
            {
                Position = cell.Position,
                Size = cell.Size,
                ClipContents = true,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _monsterStage.AddChild(clip);
            clip.AddChildSafely(layout);

            NKaiserCrabBossBackground? background =
                layout.GetNodeOrNull<NKaiserCrabBossBackground>("%KaiserCrab");
            if (background == null)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴：帝王蟹背景节点（%KaiserCrab）缺失");
                return;
            }

            //背景在 _Ready 里默认隐藏；点亮后按原版待机动画（body/left/right idle_loop）循环。
            background.SetVisible(true);

            Rect2 bounds = ResolveKaiserBounds(background);
            float scale = Math.Clamp(
                Math.Min(cell.Size.X * 0.95f / Math.Max(1f, bounds.Size.X),
                         cell.Size.Y * 0.95f / Math.Max(1f, bounds.Size.Y)),
                0.05f, 2f);
            layout.Scale = new Vector2(scale, scale);

            Vector2 center = bounds.Position + bounds.Size * 0.5f;
            layout.Position = new Vector2(
                cell.Position.X + cell.Size.X * 0.5f - center.X * scale,
                cell.Position.Y + cell.Size.Y * 0.5f - center.Y * scale);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴：帝王蟹预览创建失败: {e.Message}");
        }
    }

    /// <summary>
    /// 整只蟹在布局坐标系（图鉴设计画幅 1920×1080）里的绘制边界。
    /// 优先读 Spine 骨架的实际 bounds（当前待机姿势）；拿不到时退回按场景数值估算的整蟹范围。
    /// 注意 Spine 的 bounds 是骨架局部坐标，不含 SpineSprite 节点自身变换，必须手动乘上去。
    /// </summary>
    private static Rect2 ResolveKaiserBounds(NKaiserCrabBossBackground background)
    {
        try
        {
            Node2D? visuals = background.GetNodeOrNull<Node2D>("Visuals");
            if (visuals != null && new MegaSprite(visuals).GetSkeleton() is { } skeleton)
            {
                Rect2 local = skeleton.GetBounds();
                if (local.Size.X > 1f && local.Size.Y > 1f)
                {
                    Transform2D xf = background.Transform * visuals.Transform;
                    Vector2 a = xf * local.Position;
                    Vector2 b = xf * new Vector2(local.End.X, local.Position.Y);
                    Vector2 c = xf * local.End;
                    Vector2 d = xf * new Vector2(local.Position.X, local.End.Y);
                    Vector2 min = new(Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X)),
                                      Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y)));
                    Vector2 max = new(Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X)),
                                      Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y)));
                    Rect2 bounds = new(min, max - min);
                    MainFile.Logger.Info(
                        $"[{MainFile.ModId}] 药材图鉴：帝王蟹骨架边界 {bounds.Position}/{bounds.Size}");
                    return bounds;
                }
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴：读取帝王蟹骨架边界失败: {e.Message}");
        }

        //兜底：按钳子取景偏移（左 1020/右 1240，背景缩放 0.75）估算的整蟹范围。
        return new Rect2(-400f, 60f, 2867f, 1130f);
    }

    /// <summary>
    /// 直接创建战斗同款 NCreature 并 <c>SetupForBestiary()</c>——即怪物图鉴里的待机动画；
    /// 按 Hitbox 尺寸等比缩放并让脚底落在 cell 底部，保证整只怪物完整入画。
    /// </summary>
    private void SpawnIdleCreature(MonsterModel monster, Rect2 cell)
    {
        try
        {
            MonsterModel model = monster.ToMutable();
            model.Rng = Rng.Chaotic;
            model.SetUpForCombat();
            Creature entity = new(model, CombatSide.Enemy, null)
            {
                CombatState = new NullCombatState(),
            };
            NCreature? node = NCreature.Create(entity);
            if (node == null) return;

            _monsterStage.AddChildSafely(node);
            node.SetupForBestiary();
            FitCreature(node, cell);
            //骨架 Bounds 有时在下一帧才稳定，再校正一次。
            TaskHelper.RunSafely(FitCreatureNextFrame(node, cell));
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴：怪物待机动画创建失败（{monster.Id.Entry}）: {e.Message}");
        }
    }

    private async Task FitCreatureNextFrame(NCreature node, Rect2 cell)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (GodotObject.IsInstanceValid(node)) FitCreature(node, cell);
    }

    private static void FitCreature(NCreature node, Rect2 cell)
    {
        Vector2 hitbox = node.Hitbox.Size;
        if (hitbox.X <= 1f || hitbox.Y <= 1f) return;

        float scale = Math.Min(cell.Size.X * 0.95f / hitbox.X, cell.Size.Y * 0.95f / hitbox.Y);
        scale = Math.Clamp(scale, 0.05f, 1.6f);
        node.Scale = new Vector2(scale, scale);

        //Hitbox 是 NCreature 的局部子节点：把它的脚底中心对齐到 cell 底部中心。
        Vector2 bottomCenter = node.Hitbox.Position + new Vector2(hitbox.X * 0.5f, hitbox.Y);
        node.Position = new Vector2(
            cell.Position.X + cell.Size.X * 0.5f - bottomCenter.X * scale,
            cell.Position.Y + cell.Size.Y - bottomCenter.Y * scale);
    }

    private void AddMonsterName(MonsterModel monster, EncounterModel encounter, float x, float y, float width)
    {
        //用模型自己的 Title：千足虫三段的 Entry 是 DECIMILLIPEDE_SEGMENT_FRONT/MIDDLE/BACK，
        //但本地化键是共享的 DECIMILLIPEDE_SEGMENT.name；拼 Entry 会显示原始键（作者报“显示文件名”）。
        string name;
        try
        {
            name = monster.Title.GetFormattedText();
        }
        catch
        {
            name = Txt("monsters", monster.Id.Entry + ".name");
        }

        Label label = MakeLabel(name, 17);
        label.Position = new Vector2(x, y);
        label.Size = new Vector2(width, 30);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Modulate = encounter.RoomType switch
        {
            RoomType.Boss => new Color(0.95f, 0.4f, 0.35f),
            RoomType.Elite => new Color(0.8f, 0.55f, 0.95f),
            _ => new Color(0.93f, 0.9f, 0.8f),
        };
        _monsterStage.AddChild(label);
    }

    /// <summary>遭遇类掉落（帝皇蟹整只展示）标遭遇名，而不是半只钳子的名字。</summary>
    private void AddEncounterName(EncounterModel encounter, float y, float width)
    {
        string text;
        try
        {
            text = encounter.Title.GetFormattedText();
        }
        catch
        {
            text = encounter.Id.Entry;
        }

        Label label = MakeLabel(text, 17);
        label.Position = new Vector2(0f, y);
        label.Size = new Vector2(width, 30);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Modulate = new Color(0.95f, 0.4f, 0.35f);
        _monsterStage.AddChild(label);
    }

    private List<(MonsterModel Monster, EncounterModel Encounter)> ResolveMonsterList(HerbEntry entry)
    {
        List<(MonsterModel, EncounterModel)> list = new();
        try
        {
            if (entry.MonsterEntry is { } monsterEntry && TryResolveMonster(monsterEntry, out MonsterModel? monster, out EncounterModel? encounter)
                && monster != null && encounter != null)
            {
                list.Add((monster, encounter));
            }
            else if (entry.EncounterEntry is { } encounterEntry)
            {
                EncounterModel? enc = ModelDb.AllEncounters.FirstOrDefault(e => e.Id.Entry == encounterEntry);
                if (enc != null)
                {
                    list.AddRange(enc.AllPossibleMonsters.Select(m => (m, enc)));
                }
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 药材图鉴：敌人解析失败: {e.Message}");
        }
        return list;
    }

    private bool TryResolveMonster(string entry, out MonsterModel? monster, out EncounterModel? encounter)
    {
        monster = null;
        encounter = null;
        if (!_monsterIds.TryGetValue(entry, out ModelId? id) || id is null) return false;
        if (ModelDb.GetByIdOrNull<MonsterModel>(id) is not { } found) return false;

        EncounterModel? enc = ModelDb.AllEncounters
            .FirstOrDefault(e => e.AllPossibleMonsters.Any(m => m.Id.Entry == entry));
        if (enc == null) return false;

        monster = found;
        encounter = enc;
        return true;
    }

    // ───────────────────────── 样式助手 ─────────────────────────

    private static StyleBoxFlat KeywordTipStyle()
    {
        StyleBoxFlat sb = new()
        {
            BgColor = new Color(0.12f, 0.12f, 0.16f, 0.92f),
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            BorderColor = new Color(0.4f, 0.4f, 0.46f, 0.8f),
        };
        sb.SetBorderWidthAll(1);
        return sb;
    }

    private static Label MakeLabel(string text, int fontSize)
    {
        Label label = new() { Text = text };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    private static Label SectionHeader(string text)
    {
        Label label = MakeLabel(text, 21);
        label.Modulate = new Color(0.95f, 0.82f, 0.4f);
        return label;
    }

    private static string Txt(string table, string key)
    {
        LocString s = new(table, key);
        return s.Exists() ? s.GetFormattedText() : key;
    }

}
