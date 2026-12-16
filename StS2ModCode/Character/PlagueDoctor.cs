using System.Collections.Generic;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using BaseLib.Utils.NodeFactories;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using StS2Mod.StS2ModCode.Animation;
using StS2Mod.StS2ModCode.Cards;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Relics;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.StS2ModCode.Character;

/// <summary>
/// 瘟疫医生（Plague Doctor）——自定义角色骨架 v0.1。
/// 继承 PlaceholderCharacterModel 借用默认（静默猎手）的立绘/音效占位，
/// 后续可以逐个换成专属资源（自定义图标、场景、卡背 shader 等）。
/// PlaceholderID = "silent"：所有占位资源（立绘场景、拖尾 vfx、地图标记、
/// 能量计数器、篝火/商店动画、角色选择、攻击/施法/死亡音效等）都从静默猎手借用。
///
/// 注册方式：构造时会调 CustomContentDictionary.AddCharacter(this)，
/// 而游戏 ModelDb.Init 会自动实例化所有 mod 的模型类型，因此无需手动注册。
///
/// 起始卡组/起始遗物均为瘟疫医生专属（StrikePlagueDoctor、SecretRemedy），无占位。
/// </summary>
public class PlagueDoctor : PlaceholderCharacterModel
{
    /// <summary>占位资源前缀：静默猎手（silent）。</summary>
    public override string PlaceholderID => "silent";

    /// <summary>角色开关：取消勾选后不在选人界面/随机角色里出现（见 CharacterToggles）。</summary>
    public override bool HideFromVanillaCharacterSelect =>
        !CharacterToggles.IsEnabled(CharacterToggles.PlagueDoctorEntry);

    /// <summary>角色开关：取消勾选后图鉴不再显示这个角色。</summary>
    public override bool HideInCompendium =>
        !CharacterToggles.IsEnabled(CharacterToggles.PlagueDoctorEntry);

    // ── 多人手模（2026-11-14 作者提供，424×1200，point/rock/paper/scissors 四张）──
    // 对应本体 ui/hands/multiplayer_hand_<角色>_{point,rock,paper,scissors}.png 的位置。
    public override string CustomArmPointingTexturePath => "hands/plague_doctor_point.png".ImagePath();
    public override string CustomArmRockTexturePath => "hands/plague_doctor_rock.png".ImagePath();
    public override string CustomArmPaperTexturePath => "hands/plague_doctor_paper.png".ImagePath();
    public override string CustomArmScissorsTexturePath => "hands/plague_doctor_scissors.png".ImagePath();

    /// <summary>美味饼干（Yummy Cookie）的瘟疫医生专属贴图（128 小图 + 剪影 + 256 大图）。</summary>
    public override RelicIconData? CustomYummyCookie => new(
        "yummy_cookie_plague_doctor.png".BigRelicImagePath(),
        "yummy_cookie_plague_doctor.png".RelicImagePath(),
        "yummy_cookie_plague_doctor_outline.png".RelicImagePath());

    /// <summary>
    /// 选人音效（在选人界面点下这个角色的头像后播放）。
    ///
    /// **必须覆写**：BaseLib 的 <see cref="PlaceholderCharacterModel"/> 把这个属性重定向到占位角色
    /// （<c>event:/sfx/characters/{PlaceholderID}/{PlaceholderID}_select</c>）——
    /// 不覆写就会听见**静默猎手**的选人音效（本角色 PlaceholderID = silent，玩家实测报过）。
    ///
    /// 这里指回**本角色自己的**事件路径；该事件在本体 FMOD bank 里并不存在，
    /// 所以它只是给 <see cref="StS2ModCode.Patches.CharacterSfxPatch"/> 一个可识别的落点——
    /// 补丁会把它换成 <c>res://StS2Mod/sounds/plague_doctor_select.wav</c>；
    /// 没放音频文件时表现为**静音**（不会再串到别的角色）。
    /// </summary>
    public override string CharacterSelectSfx =>
        $"event:/sfx/characters/{Id.Entry.ToLowerInvariant()}/{Id.Entry.ToLowerInvariant()}_select";

    /// <summary>角色选择界面背景：自定义瘟疫医生背景场景（全屏 TextureRect 铺图）。</summary>
    public override string CustomCharacterSelectBg =>
        "res://StS2Mod/scenes/char_select_bg_plague_doctor.tscn";

    /// <summary>选人按钮头像（132×195 竖图，对应游戏本体 char_select_{角色}.png）。</summary>
    public override string CustomCharacterSelectIconPath =>
        "res://StS2Mod/images/char_select/plague_doctor/icon.png";

    /// <summary>小图标（方形，对应游戏本体 character_icon_{角色}.png，用于战斗顶栏/事件等处）。</summary>
    public override string CustomIconTexturePath =>
        "res://StS2Mod/images/char_select/plague_doctor/character_icon.png";

    /// <summary>角色图标场景（Character.Icon，地图/顶栏左上角头像等由场景构建，TextureRect cover 显示小头像）。</summary>
    public override string CustomIconPath =>
        "res://StS2Mod/scenes/char_icon_plague_doctor.tscn";

    /// <summary>
    /// 小图标的剪影层：游戏会在小头像**后面**叠一层纯色剪影（本体素材是 character_icon_{角色}_outline.png，
    /// **88×88 白色剪影**，由引擎自行上色）。不覆写就会沿用占位角色（silent → 实际取到 defect）的剪影——
    /// 表现为"头像后面有个别人家的黑影"。
    ///
    /// 做法与吟游诗人一致：取头像 alpha 向外扩 8px、填纯白，再缩到 88×88
    /// （大图 icon_outline.png 留在同目录备用，实际只用 88² 这张）。
    /// </summary>
    public override string CustomIconOutlineTexturePath =>
        "res://StS2Mod/images/char_select/plague_doctor/character_icon_outline.png";

    //三个自定义场景路径：属性与"提前注册转换"共用一份，避免改路径时漏改。
    private const string EnergyCounterScenePath = "res://StS2Mod/scenes/energy_counter_plague_doctor.tscn";
    private const string RestSiteScenePath = "res://StS2Mod/scenes/rest_site_plague_doctor.tscn";
    private const string MerchantScenePath = "res://StS2Mod/scenes/merchant_plague_doctor.tscn";

    /// <summary>
    /// 战斗手牌区大能量计数器：自定义贴图计数器场景（纯 Godot 节点，BaseLib 运行时转 NEnergyCounter，
    /// 数字 Label 自动生成并绑定）。不覆写则回退 PlaceholderID=silent 的猎手计数器。
    /// </summary>
    public override string CustomEnergyCounterPath => EnergyCounterScenePath;

    /// <summary>
    /// 自己把三个自定义场景登记进 BaseLib 的"场景转换表"（路径 → 目标引擎节点类型）。
    ///
    /// BaseLib 本来会在 `ModelDb.Preload` 的 postfix 里替我们登记（CustomCharacterModel.RegisterSceneConversions），
    /// 但那个 postfix 只要 Preload 抛异常就会被整个跳过——实测玩家环境里
    /// ArisaMod（ShadowSTS2VerseMod）× IntoTheSpireverse 的组合会让 Preload 抛 CanonicalModelException，
    /// 于是我们的场景一个都没登记：计数器留成裸 Godot.Control，别的 mod 一旦
    /// (NEnergyCounter) 硬转换就崩在"进战斗"那一步（InvalidCastException）。
    ///
    /// 这里在初始化时自己登记一遍：早于任何场景实例化，且不依赖别人的 postfix 跑没跑完。
    /// 同路径同类型重复登记无害（表以路径为键，同类型只覆盖）。
    /// </summary>
    public static void RegisterCustomSceneConversions()
    {
        EnergyCounterScenePath.RegisterSceneForConversion<NEnergyCounter>();
        RestSiteScenePath.RegisterSceneForConversion<NRestSiteCharacter>();
        MerchantScenePath.RegisterSceneForConversion<NMerchantCharacter>();
    }

    /// <summary>战斗立绘静态图路径（与其他角色同构：images/skins/plague_doctor_model.png；序列帧缺失时回退到它）。</summary>
    private const string StaticModelPath = "res://StS2Mod/images/skins/plague_doctor_model.png";

    /// <summary>商店商人形象：贴图版 NMerchantCharacter 场景（只有一套）。</summary>
    public override string CustomMerchantAnimPath => MerchantScenePath;

    /// <summary>
    /// 休息处形象：静态图场景（单根 Sprite2D）。
    /// BaseLib 的 NRestSiteCharacterFactory 会自动把它转换成 NRestSiteCharacter，
    /// 并按图尺寸生成 Hitbox、补齐 SelectionReticle / 思考气泡锚点（无需手写游戏脚本）。
    /// 尺寸由 PNG 像素决定（转换时源节点的 scale 不生效）：当前图 605×503，屏幕高 ≈264px 与原版一致。
    /// </summary>
    public override string CustomRestSiteAnimPath => RestSiteScenePath;

    /// <summary>角色 id（即本地化 key 的类名部分，如 STS2MOD-PLAGUE_DOCTOR.title）。</summary>
    public const string CharacterId = "PlagueDoctor";

    /// <summary>角色主色调：#1dd9af 瘟疫青。用于名字、卡背、遗物池边框等。</summary>
    public static readonly Color Color = new("1dd9af");

    /// <summary>
    /// 地图上拖路径时那道画笔的颜色。本体默认是 <c>Colors.Black</c>（不覆写就沿用），
    /// 在暗色地图上几乎看不见 —— 用角色主色（瘟疫青，饱和度够、够亮）。
    /// 本体各角色也都是各自指定一个中深色（红/紫/蓝/绿…）。
    /// </summary>
    public override Color MapDrawingColor => Color;

    /// <summary>
    /// 联机时画给队友看的**目标线**颜色（你指向某个敌人时那条线）。
    /// 本体每个角色都把它和画笔色成对指定，且取同族**更亮一档**的颜色
    /// （静默猎手 CB282B → E15847FF、防御者 2F6729 → 2EBD5EFF）。
    /// </summary>
    public override Color RemoteTargetingLineColor => TargetingLineColor;

    /// <summary>联机目标线用的亮青（瘟疫青提亮一档）。</summary>
    public static readonly Color TargetingLineColor = new("7df0d8");

    /// <summary>
    /// 战斗中角色的目标站高（像素）。基准 = 原版战斗角色（静默猎手 Bounds 高 ≈ 244，脚下为原点）。
    /// 实际缩放按"首帧贴图非透明区域的高度"换算，因此换画布/换取景不需要改这里；视觉偏高/偏矮时微调此值即可。
    ///
    /// 2026-09-29：250 → 275（+10%）。原因是"非透明区域高"里含帽子/羽饰/斗篷等外延，
    /// 按它换算出的**身体**比原版显小；抬高此值即整体等比放大，CenterPos / IntentPos / Bounds
    /// 都按此常量换算，会同步跟上。转身（SurroundedPower 翻 Scale.X）不受影响：序列帧驱动器
    /// 写 Scale 时保留 Scale.X 的符号（见 *SequenceAnimator.ApplyStateTransform）。
    /// </summary>
    private const float CharacterHeightPx = 275f;

    /// <summary>
    /// 自定义战斗模型。两种路线按素材自动择优：
    ///  ① 序列帧（非 Spine 路线）：存在 res://StS2Mod/animations/plague_doctor/&lt;状态&gt;/frame_*.png
    ///     时，绑定工厂 Sprite2D 逐帧改贴图播放，由 Animation/PlagueSequenceAnimator 驱动切帧；
    ///  ② 静态立绘（原路线）：直接由 PNG 生成 NCreatureVisuals（NodeFactory.CreateFromResource）。
    /// 序列帧缺失时回退静态立绘；动画/音效等其余占位仍由 PlaceholderID（silent）提供。
    /// </summary>
    public override NCreatureVisuals? CreateCustomVisuals()
    {
        //① 序列帧路线：素材存在才走。
        var sequence = PlagueSequenceAnimator.TryCreate();

        Texture2D? tex = sequence?.FirstTexture;

        //② 回退：静态立绘。
        if (tex == null)
        {
            sequence = null;
            tex = ResourceLoader.Exists(StaticModelPath) ? ResourceLoader.Load<Texture2D>(StaticModelPath) : null;
        }

        if (tex == null)
        {
            MainFile.Logger.Warn("无法加载瘟疫医生模型贴图，回退默认占位模型");
            return null;
        }

        var visuals = NodeFactory<NCreatureVisuals>.CreateFromResource(tex);

        //序列帧：绑定工厂生成的 %Visuals(Sprite2D)，由驱动器逐帧改它的贴图（不替换节点——
        //替换会导致 %Visuals 唯一名解析失效，缩放/定位全部落空，角色保持原始像素尺寸）。
        if (sequence != null)
        {
            if (visuals.GetNodeOrNull<Sprite2D>("%Visuals") is { } bodySprite)
            {
                sequence.BindTo(bodySprite);
                visuals.AddChild(sequence);
            }
            else
            {
                MainFile.Logger.Warn("[StS2Mod] 找不到 %Visuals，序列帧驱动器未挂载");
            }
        }

        //尺寸对齐原版角色：优先测量首帧贴图"非透明区域"的实际像素高度再换算缩放，
        //这样不同画布/取景（立绘 1668×2388 或序列帧 720×720）都能得到一致的世界尺寸。
        //测量失败时退回按画布高度的旧基准（约 300px）。Bounds 同步缩放以保持点击/意图位置正确。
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
                //把角色"脚底中点"对齐到节点原点（原版角色以脚为基准站位）：
                //图像坐标(y 向下) → 节点坐标：脚底相对图像中心的偏移 × scale 后反向。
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
                //factory 把 Visuals 定位在原始像素坐标 (0, -H/2)——必须同步缩放，
                //否则视觉锚点停留在未缩放位置（-1194），飘出战斗场景看不到。
                body.Position *= scale;
            }
        }

        //工厂按"原始画布像素"创建 %Bounds 与标记点（CenterPos/IntentPos…），必须换算到缩放后的空间：
        //  - Bounds 不缩放 → Hitbox/血条/房间布局按原始巨大尺寸计算；
        //  - 标记点不缩放 → 引擎的 VFX/伤害数字落点（VfxSpawnPosition）停在高处（表现为"头顶"）。
        //立即处理 + TreeEntered 兜底（幂等，见方法注释）。实测 TreeEntered 回调不一定会触发，
        //因此不能只依赖它——这正是"补齐标记点日志从未出现"的原因。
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
    private const string AppliedMeta = "StS2ModScaled";

    /// <summary>
    /// 把工厂按原始画布像素创建的几何换算到缩放后的空间（幂等）：
    ///  - 所有 Marker2D 子节点（CenterPos/IntentPos/TalkPos…）的 Position *= scale；
    ///  - %Bounds（Control）的 Size/Position *= scale。
    /// 首次调用时打印一次子节点清单（含类型与坐标），便于确认工厂实际创建了什么。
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

            MainFile.Logger.Info($"[StS2Mod] visuals 直接子节点({visuals.GetChildCount()}): {string.Join(" | ", parts)}");
        }

        foreach (var child in visuals.GetChildren())
        {
            if (child is Marker2D marker && !marker.HasMeta(AppliedMeta))
            {
                marker.Position *= scale;
                marker.SetMeta(AppliedMeta, true);
                MainFile.Logger.Info($"[StS2Mod] 标记点 %{marker.Name} 缩放后 @ {marker.Position}");
            }
        }

        if (FindDirect(visuals, "Bounds") is Control bounds && !bounds.HasMeta(AppliedMeta))
        {
            bounds.Size *= scale;
            bounds.Position *= scale;
            bounds.SetMeta(AppliedMeta, true);
        }
    }

    /// <summary>补齐引擎期望的标记点（已存在则跳过）。见 EnsureMarker 注释。</summary>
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
    /// 原版玩家角色 silent.tscn 以站高 244 为基准：CenterPos = -146（≈0.60×站高）、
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
        MainFile.Logger.Info($"[StS2Mod] 已补齐标记点 %{uniqueName} @ {position}");
    }

    /// <summary>
    /// 死亡动画等待时长 = die 素材实际时长（序列帧路线下由代码播放，
    /// 引擎若读取此值即可等待播完再推进死亡流程；无素材时为 0，行为不变）。
    /// </summary>
    public override float DeathAnimTime =>
        PlagueSequenceAnimator.ProbeStateDuration(PlagueSequenceAnimator.StateDie);

    public override Color NameColor => Color;
    public override CharacterGender Gender => CharacterGender.Masculine;
    public override int StartingHp => 66;

    /// <summary>起始卡组：4 打击 + 4 防御（专属基础卡）+ 阴狠 + 猛毒。</summary>
    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikePlagueDoctor>(), ModelDb.Card<StrikePlagueDoctor>(),
        ModelDb.Card<StrikePlagueDoctor>(), ModelDb.Card<StrikePlagueDoctor>(),
        ModelDb.Card<DefendPlagueDoctor>(), ModelDb.Card<DefendPlagueDoctor>(),
        ModelDb.Card<DefendPlagueDoctor>(), ModelDb.Card<DefendPlagueDoctor>(),
        ModelDb.Card<Insidious>(), ModelDb.Card<Virulent>()
    ];

    /// <summary>起始遗物：神秘香囊（战斗开始获得 3 层再生，休息处可调香）。</summary>
    public override IReadOnlyList<RelicModel> StartingRelics => [ModelDb.Relic<SecretRemedy>()];

    //三个专属池
    public override CardPoolModel CardPool => ModelDb.CardPool<PlagueDoctorCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<PlagueDoctorRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<PlagueDoctorPotionPool>();
}