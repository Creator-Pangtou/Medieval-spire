using System.Collections.Generic;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using BaseLib.Utils.NodeFactories;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using StS2Mod.BardCode.Animation;
using StS2Mod.BardCode.Cards;
using StS2Mod.BardCode.Relics;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.BardCode.Character;

/// <summary>
/// 吟游诗人（Bard）——独立模组 BardMod 的角色骨架。
///
/// 注册方式：构造时会调 CustomContentDictionary.AddCharacter(this)，
/// 而游戏 ModelDb.Init 会自动实例化所有 mod 的模型类型，因此无需手动注册。
///
/// 命名空间刻意是 StS2Mod.BardCode 而非 BardMod.*：BaseLib 的模型 ID 前缀取自
/// 命名空间第一段，所以本角色的 ID 是 STS2MOD-BARD，与瘟疫医生同前缀。
/// 将来合并进 StS2Mod 工程时命名空间一个字都不用改，存档/解锁数据无缝。
///
/// 美术：战斗视觉走序列帧路线（非 Spine）——素材放 animations/bard/&lt;状态&gt;/frame_*.png 即生效，
/// 由 Animation/BardSequenceAnimator 驱动；缺素材时回退静态立绘（arts/bard.png → images/skins/model.png，
/// 两者同一份画）。选人界面（背景 / 按钮头像 / 小图标 / 图标场景）、休息处、商店形象均已自备，
/// 见 images/char_select、images/character 与 scenes/；仍未自备的（地图标记、音效）由 PlaceholderID = "defect" 借用。
/// </summary>
public class Bard : PlaceholderCharacterModel
{
    /// <summary>占位资源前缀：故障机器人（defect）。尚未自备的视觉资源（地图标记、音效）仍借它。</summary>
    public override string PlaceholderID => "defect";

    /// <summary>角色开关：取消勾选后不在选人界面/随机角色里出现（见 CharacterToggles）。</summary>
    public override bool HideFromVanillaCharacterSelect =>
        !CharacterToggles.IsEnabled(CharacterToggles.BardEntry);

    /// <summary>角色开关：取消勾选后图鉴不再显示这个角色。</summary>
    public override bool HideInCompendium =>
        !CharacterToggles.IsEnabled(CharacterToggles.BardEntry);

    // ── 多人手模（2026-11-14 作者提供，424×1200，point/rock/paper/scissors 四张）──
    public override string CustomArmPointingTexturePath => "hands/bard_point.png".ImagePath();
    public override string CustomArmRockTexturePath => "hands/bard_rock.png".ImagePath();
    public override string CustomArmPaperTexturePath => "hands/bard_paper.png".ImagePath();
    public override string CustomArmScissorsTexturePath => "hands/bard_scissors.png".ImagePath();

    /// <summary>美味饼干（Yummy Cookie）的吟游诗人专属贴图（128 小图 + 剪影 + 256 大图）。</summary>
    public override RelicIconData? CustomYummyCookie => new(
        "yummy_cookie_bard.png".BigRelicImagePath(),
        "yummy_cookie_bard.png".RelicImagePath(),
        "yummy_cookie_bard_outline.png".RelicImagePath());

    /// <summary>
    /// 选人音效（在选人界面点下这个角色的头像后播放）。
    ///
    /// **必须覆写**：BaseLib 的 <see cref="PlaceholderCharacterModel"/> 把这个属性重定向到占位角色
    /// （<c>event:/sfx/characters/{PlaceholderID}/{PlaceholderID}_select</c>）——
    /// 不覆写就会听见**故障机器人**的选人音效（本角色 PlaceholderID = defect，与瘟疫医生同一处坑）。
    ///
    /// 这里指回**本角色自己的**事件路径；该事件在本体 FMOD bank 里并不存在，
    /// 所以它只是给 <see cref="StS2ModCode.Patches.CharacterSfxPatch"/> 一个可识别的落点——
    /// 补丁会把它换成 <c>res://StS2Mod/sounds/bard_select.wav|ogg</c>；
    /// 目前还没放吟游诗人的音频文件，所以暂时是**静音**（不会再串到别的角色）。
    /// </summary>
    public override string CharacterSelectSfx =>
        $"event:/sfx/characters/{Id.Entry.ToLowerInvariant()}/{Id.Entry.ToLowerInvariant()}_select";

    /// <summary>战斗界面手牌左侧的大能量计数器场景。</summary>
    private const string EnergyCounterScenePath = "res://StS2Mod/scenes/energy_counter_bard.tscn";

    /// <summary>休息处（篝火）立绘场景：席地而坐的 bard，靠火堆木桩落座。</summary>
    private const string RestSiteScenePath = "res://StS2Mod/scenes/rest_site_bard.tscn";

    /// <summary>商店（商人）形象场景：思考姿态的 bard。</summary>
    private const string MerchantScenePath = "res://StS2Mod/scenes/merchant_bard.tscn";

    /// <summary>
    /// 商店商人形象：贴图版 NMerchantCharacter 场景（自己挂游戏脚本 + 单根 Sprite2D）。
    /// 不覆写则回退 PlaceholderID 指定角色的商人形象。
    /// </summary>
    public override string CustomMerchantAnimPath => MerchantScenePath;

    /// <summary>
    /// 休息处角色：BaseLib 的 NRestSiteCharacterFactory 会把这个场景转成 NRestSiteCharacter，
    /// 并按 **PNG 像素尺寸**生成 Hitbox（源节点的 scale 不生效，所以图像要先按原版尺度出好）。
    /// 不覆写则回退 PlaceholderID 指定角色（故障机器人）的休息姿态。
    /// </summary>
    public override string CustomRestSiteAnimPath => RestSiteScenePath;

    /// <summary>
    /// 战斗手牌区的大能量计数器：自定义贴图计数器场景（纯 Godot 节点，BaseLib 运行时转 NEnergyCounter，
    /// 数字 Label 由引擎绑定）。**不覆写就会回退到 PlaceholderID 指定的角色**——
    /// 也就是故障机器人的球，这正是玩家报过的"能量球看着还是故障机器人的"。
    /// </summary>
    public override string CustomEnergyCounterPath => EnergyCounterScenePath;

    /// <summary>
    /// 自己把自定义场景登记进 BaseLib 的"场景转换表"（路径 → 目标引擎节点类型）。
    ///
    /// BaseLib 本会在 `ModelDb.Preload` 的 postfix 里替我们登记，但那个 postfix 只要 Preload
    /// 抛异常就会被整个跳过（瘟疫医生实测：ArisaMod × IntoTheSpireverse 的组合会让它抛
    /// CanonicalModelException）——届时计数器会留成裸 Godot.Control，别的 mod 一硬转换就崩。
    /// 这里在初始化时自己登记一遍，早于任何场景实例化，且不依赖别人的 postfix。
    /// 同路径同类型重复登记无害（表以路径为键）。
    /// </summary>
    public static void RegisterCustomSceneConversions()
    {
        EnergyCounterScenePath.RegisterSceneForConversion<NEnergyCounter>();
        RestSiteScenePath.RegisterSceneForConversion<NRestSiteCharacter>();
        MerchantScenePath.RegisterSceneForConversion<NMerchantCharacter>();
    }

    /// <summary>角色选择界面背景：自定义吟游诗人背景场景（全屏 TextureRect 铺图）。</summary>
    public override string CustomCharacterSelectBg =>
        "res://StS2Mod/scenes/char_select_bg_bard.tscn";

    /// <summary>选人按钮头像（132×195 竖图，对应游戏本体 char_select_{角色}.png）。</summary>
    public override string CustomCharacterSelectIconPath =>
        "res://StS2Mod/images/char_select/bard/icon.png";

    /// <summary>
    /// 小图标（对应本体 character_icon_{角色}.png，用于战斗顶栏 / 先古对话 / 运行历史 / 联机大厅等）。
    ///
    /// ⚠️ **必须与本体同规格（88×88）**：这些槽位是**按原生尺寸**贴图、不缩放的 ——
    /// 用大图（曾用 1254×1254 的 small_icon.png）会在**结算/运行历史界面上铺满整屏**（玩家报过）。
    /// 大图仍由 scenes/char_icon_bard.tscn 使用（那里的节点有自己的尺寸、会缩放）。
    /// </summary>
    public override string CustomIconTexturePath =>
        "res://StS2Mod/images/char_select/bard/character_icon.png";

    /// <summary>角色图标场景（Character.Icon，地图/顶栏左上角头像等由场景构建，TextureRect cover 显示小头像）。</summary>
    public override string CustomIconPath =>
        "res://StS2Mod/scenes/char_icon_bard.tscn";

    /// <summary>
    /// 小图标的剪影层：游戏会在小头像**后面**叠一层纯色剪影（原版素材是 character_icon_{角色}_outline.png，88×88 白色剪影，
    /// 由引擎自行上色）。不覆写就会沿用占位角色（defect）的剪影——表现为"头像后面有个故障机器人的黑影"。
    /// </summary>
    public override string CustomIconOutlineTexturePath =>
        "res://StS2Mod/images/char_select/bard/character_icon_outline.png";

    /// <summary>角色 id（即本地化 key 的类名部分，如 STS2MOD-BARD.title）。</summary>
    public const string CharacterId = "Bard";

    /// <summary>
    /// 角色主色调（名字/文字）：取自 arts/bard.png 立绘的米白高光（袖子受光面、羽饰）。
    /// </summary>
    public static readonly Color Color = new("dcd0c0");

    /// <summary>
    /// 卡背 / 牌库图标 / 遗物池边框色：暖麦色，与立绘的鲁特琴木色同族。
    /// 刻意比主色调更饱和（S≈44% vs 米白 S≈13%）——卡背走 HSV shader 重上色，
    /// 低饱和色会让卡框失去明暗层次、看起来像"没上色"。
    /// </summary>
    public static readonly Color CardFrameColor = new("d9b779");

    /// <summary>
    /// 地图上拖路径时那道画笔的颜色。本体默认是 <c>Colors.Black</c>（不覆写就沿用），
    /// 在一片暗色地图上几乎看不见 —— 借用角色自己的暖麦色（与卡背同色），
    /// 既贴合角色、又能看清。本体各角色也都是各自指定一个中深色（红/紫/蓝/绿…）。
    /// </summary>
    public override Color MapDrawingColor => CardFrameColor;

    /// <summary>
    /// 联机时画给队友看的**目标线**颜色（你指向某个敌人时那条线）。本体每个角色都把它
    /// 和画笔色成对指定，且取同族**更亮一档**的颜色（静默猎手 CB282B → E15847FF、
    /// 防御者 2F6729 → 2EBD5EFF）——不覆写就沿用默认黑，联机时同样看不见。
    /// </summary>
    public override Color RemoteTargetingLineColor => TargetingLineColor;

    /// <summary>联机目标线用的亮麦色（暖麦色提亮一档）。</summary>
    public static readonly Color TargetingLineColor = new("f2dca6");

    /// <summary>战斗中角色立绘（静态图，透明底全身像）。</summary>
    private const string StaticModelPath = "res://StS2Mod/images/skins/model.png";

    /// <summary>
    /// 战斗中角色的目标站高（像素）。基准 = 原版战斗角色（静默猎手 Bounds 高 ≈ 244，脚下为原点）。
    /// 实际缩放按"贴图非透明区域的高度"换算，因此换画布/换立绘不需要改这里。
    ///
    /// 2026-09-29：250 → 275（+10%）。同瘟疫医生：非透明区域含帽子/羽饰，按它换算的身体显小；
    /// 抬高此值即等比放大，CenterPos / IntentPos / Bounds 均按此常量换算，会同步跟上。
    /// 转身（SurroundedPower 翻 %Visuals.Scale.X）不受影响（驱动器保留符号）。
    /// </summary>
    private const float CharacterHeightPx = 275f;

    /// <summary>
    /// 自定义战斗模型。两条路线按素材自动择优：
    ///  ① 序列帧（非 Spine 路线）：存在 res://StS2Mod/animations/bard/&lt;状态&gt;/frame_*.png 时，
    ///     由 PNG 现场生成 NCreatureVisuals，再绑定 Animation/BardSequenceAnimator 逐帧换贴图；
    ///  ② 静态立绘：无序列帧素材时退回单张立绘 PNG。
    /// 两者都缺失时返回 null，自动回退 PlaceholderID（defect）的模型，不会崩。
    /// </summary>
    public override NCreatureVisuals? CreateCustomVisuals()
    {
        //① 序列帧路线：素材存在才走（首帧贴图即 idle 首帧，作为尺寸测量与脚底锚点的基准）。
        var sequence = BardSequenceAnimator.TryCreate();
        Texture2D? tex = sequence?.FirstTexture;

        //② 回退静态立绘：无序列帧素材时。
        if (tex == null)
        {
            sequence = null;
            tex = ResourceLoader.Exists(StaticModelPath)
                ? ResourceLoader.Load<Texture2D>(StaticModelPath)
                : null;
        }

        if (tex == null)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 立绘缺失（{StaticModelPath}），回退占位模型 defect");
            return null;
        }

        var visuals = NodeFactory<NCreatureVisuals>.CreateFromResource(tex);

        // 尺寸对齐原版角色：优先测量贴图"非透明区域"的实际像素高度再换算缩放，
        // 这样不同画布/取景（正方形 1254×1254 也能正确换算）都得到一致的世界尺寸。
        // 测量失败时退回按画布高度的旧基准（约 300px）。Bounds 同步缩放以保持点击/意图位置正确。
        var image = tex.GetImage();
        var used = default(Rect2I);
        bool measured = false;
        if (image != null)
        {
            used = image.GetUsedRect();
            measured = used.Size.Y > 0;
        }

        float scale = measured
            ? CharacterHeightPx / used.Size.Y
            : 300f / tex.GetSize().Y;

        if (visuals.GetNodeOrNull("%Visuals") is Node2D body)
        {
            body.Scale = new Vector2(scale, scale);
            if (measured)
            {
                // 把角色"脚底中点"对齐到节点原点（原版角色以脚为基准站位）：
                // 图像坐标(y 向下) → 节点坐标：脚底相对图像中心的偏移 × scale 后反向。
                float imgW = tex.GetSize().X;
                float imgH = tex.GetSize().Y;
                float feetY = used.Position.Y + used.Size.Y;
                float centerX = used.Position.X + used.Size.X / 2f;
                body.Position = new Vector2(
                    -(centerX - imgW / 2f) * scale,
                    -(feetY - imgH / 2f) * scale);
            }
            else
            {
                // factory 把 Visuals 定位在原始像素坐标 (0, -H/2)——必须同步缩放，
                // 否则视觉锚点停留在未缩放位置，飘出战斗场景看不到。
                body.Position *= scale;
            }

            // 序列帧：绑定工厂生成的 %Visuals(Sprite2D)，由驱动器逐帧改它的贴图。
            // 必须在上面算完 Scale/Position **之后**绑定——驱动器要拿这份"基准位置/缩放"
            // 反推参考状态的脚底锚点，用于给画布/比例都不同的 die 素材做补偿。
            // 注意**不替换节点**：替换会让 % 唯一名解析与引擎侧的节点引用失效（缩放/定位全部落空）。
            if (sequence != null)
            {
                if (body is Sprite2D bodySprite)
                {
                    sequence.BindTo(bodySprite);
                    visuals.AddChild(sequence);
                }
                else
                {
                    MainFile.Logger.Warn(
                        $"[{MainFile.ModId}] %Visuals 不是 Sprite2D（{body.GetType().Name}），序列帧驱动器未挂载");
                }
            }
        }

        // 工厂按"原始画布像素"创建 %Bounds 与标记点（CenterPos/IntentPos…），必须换算到缩放后的空间：
        //  - Bounds 不缩放 → Hitbox/血条/房间布局按原始巨大尺寸计算；
        //  - 标记点不缩放 → 引擎的 VFX/伤害数字落点（VfxSpawnPosition）停在高处（表现为"头顶"）。
        // 立即处理 + TreeEntered 兜底（幂等，见方法注释）。实测 TreeEntered 回调不一定会触发，
        // 因此不能只依赖它。
        ApplyScaleToFactoryNodes(visuals, scale);
        EnsureEngineMarkers(visuals);
        visuals.TreeEntered += () =>
        {
            ApplyScaleToFactoryNodes(visuals, scale);
            EnsureEngineMarkers(visuals);
        };

        return visuals;
    }

    /// <summary>幂等标记的键（防止同一节点被重复缩放；TreeEntered 可能多次触发）。</summary>
    private const string AppliedMeta = "BardModScaled";

    /// <summary>
    /// 把工厂按原始画布像素创建的几何换算到缩放后的空间（幂等）：
    ///  - 所有 Marker2D 子节点（CenterPos/IntentPos/TalkPos…）的 Position *= scale；
    ///  - %Bounds（Control）的 Size/Position *= scale。
    /// 首次调用时打印一次子节点清单，便于确认工厂实际创建了什么。
    /// </summary>
    private static void ApplyScaleToFactoryNodes(NCreatureVisuals visuals, float scale)
    {
        if (!visuals.HasMeta(AppliedMeta))
        {
            visuals.SetMeta(AppliedMeta, true);
            var parts = new List<string>();
            foreach (var child in visuals.GetChildren())
            {
                parts.Add($"{child.Name}({child.GetType().Name})" + (child is Node2D n2 ? $"@{n2.Position}" : ""));
            }

            MainFile.Logger.Info($"[{MainFile.ModId}] visuals 直接子节点({visuals.GetChildCount()}): {string.Join(" | ", parts)}");
        }

        foreach (var child in visuals.GetChildren())
        {
            if (child is Marker2D marker && !marker.HasMeta(AppliedMeta))
            {
                marker.Position *= scale;
                marker.SetMeta(AppliedMeta, true);
                MainFile.Logger.Info($"[{MainFile.ModId}] 标记点 %{marker.Name} 缩放后 @ {marker.Position}");
            }
        }

        if (FindDirect(visuals, "Bounds") is Control bounds && !bounds.HasMeta(AppliedMeta))
        {
            bounds.Size *= scale;
            bounds.Position *= scale;
            bounds.SetMeta(AppliedMeta, true);
        }
    }

    /// <summary>补齐引擎期望的唯一名标记点（已存在则跳过）。</summary>
    private static void EnsureEngineMarkers(NCreatureVisuals visuals)
    {
        EnsureMarker(visuals, "CenterPos", new Vector2(0f, -0.60f * CharacterHeightPx));
        EnsureMarker(visuals, "IntentPos", new Vector2(0f, -1.24f * CharacterHeightPx));
    }

    /// <summary>先按唯一名找，再按普通子节点名找（未入树时唯一名可能尚未注册）。</summary>
    private static Node? FindDirect(NCreatureVisuals visuals, string name)
        => visuals.GetNodeOrNull(name) ?? visuals.GetNodeOrNull("%" + name);

    /// <summary>
    /// 补齐引擎期望的唯一名标记点（已存在则跳过）。
    ///
    /// 背景：NCreatureVisuals._Ready 会读取 %CenterPos / %IntentPos / %OrbPos / %TalkPos，
    /// 用于获得 power / 格挡盾牌等 VFX 与伤害/治疗数字的落点（VfxSpawnPosition），
    /// 但 BaseLib 工厂只创建 Bounds + Visuals，标记点全缺 → 落点回退到错误参照（表现为偏高/头顶）。
    /// 原版玩家角色以站高 244 为基准：CenterPos = -146（≈0.60×站高）、
    /// IntentPos = -302（≈1.24×站高）；此处按同一比例用 CharacterHeightPx 换算。
    /// 运行时代码创建的节点需设置 Owner + UniqueNameInOwner 才能被 % 查找命中。
    /// </summary>
    private static void EnsureMarker(NCreatureVisuals visuals, string uniqueName, Vector2 position)
    {
        if (visuals.GetNodeOrNull(uniqueName) is not null)
        {
            return;
        }

        var marker = new Marker2D
        {
            Name = uniqueName,
            Position = position,
        };
        visuals.AddChild(marker);
        marker.Owner = visuals;
        marker.UniqueNameInOwner = true;
        MainFile.Logger.Info($"[{MainFile.ModId}] 已补齐标记点 %{uniqueName} @ {position}");
    }

    /// <summary>
    /// 死亡动画等待时长 = die 素材实际时长（49 帧 ÷ 24fps ≈ 2.04s）。
    /// 序列帧路线下由驱动器播放并在末帧停留；引擎若读取此值即等待播完再推进死亡流程，
    /// 无素材时为 0、行为与以前一致。
    /// 注：BaseLib 文档注明该属性只在"用 Godot 动画且动画名含 Dead/die"时才被调用，
    /// 本角色是纯贴图换帧，因此这里主要是给引擎留一个正确值，不依赖它。
    /// </summary>
    public override float DeathAnimTime => BardSequenceAnimator.ProbeStateDuration(BardSequenceAnimator.StateDie);

    public override Color NameColor => Color;

    /// <summary>
    /// 战斗内能量计数器数字的**描边色**。
    ///
    /// 本体默认值是 <c>#0000000D</c>（黑色、透明度只有 5%，等于没有描边）；
    /// 吟游诗人的能量宝石是浅米色，白色数字在浅底上没有描边几乎看不清
    /// ——与圣骑士 2026-11-09 那次同一问题（2026-12-08 反馈补上）。
    /// 取深暖棕，既贴金色主题又保证对比度。
    /// </summary>
    public override Color EnergyLabelOutlineColor => new("2b1d0a");

    public override CharacterGender Gender => CharacterGender.Masculine;
    public override int StartingHp => 70;

    /// <summary>起始卡组：4 打击 + 4 防御（专属基础卡）+ 和弦 + 尾音。</summary>
    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikeBard>(), ModelDb.Card<StrikeBard>(),
        ModelDb.Card<StrikeBard>(), ModelDb.Card<StrikeBard>(),
        ModelDb.Card<DefendBard>(), ModelDb.Card<DefendBard>(),
        ModelDb.Card<DefendBard>(), ModelDb.Card<DefendBard>(),
        ModelDb.Card<Chord>(), ModelDb.Card<FinalNote>()
    ];

    /// <summary>起始遗物：鲁特琴（每回合开始将一张琴音置入手牌）。Starter 不进奖励桶，必须在此挂载。</summary>
    public override IReadOnlyList<RelicModel> StartingRelics => [ModelDb.Relic<Lute>()];

    // 三个专属池
    public override CardPoolModel CardPool => ModelDb.CardPool<BardCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<BardRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<BardPotionPool>();
}
