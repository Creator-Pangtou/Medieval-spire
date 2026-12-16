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
using StS2Mod.PaladinCode.Animation;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.PaladinCode.Relics;
using StS2Mod.StS2ModCode;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.PaladinCode.Character;

/// <summary>
/// 圣骑士（The Paladin）——独立模组 PaladinMod 的角色骨架。
///
/// 注册方式：构造时会调 CustomContentDictionary.AddCharacter(this)，
/// 而游戏 ModelDb.Init 会自动实例化所有 mod 的模型类型，因此无需手动注册。
///
/// 命名空间刻意是 StS2Mod.PaladinCode 而非 PaladinMod.*：BaseLib 的模型 ID 前缀取自
/// 命名空间第一段，所以本角色的 ID 是 STS2MOD-PALADIN，与瘟疫医生/吟游诗人/盗贼同前缀。
/// 将来合并进 StS2Mod 工程时命名空间一个字都不用改，存档/解锁数据无缝。
///
/// 机制（2026-11-02 设计稿）：**荣耀**是 -25..25 的双向资源——正数提升卡牌获得的格挡，
/// 负数提升造成的攻击伤害；**韧性**在失去生命值时按层数减免；初始遗物「十字吊坠」负责
/// "格挡伤害时获得荣耀 / 失去生命时失去荣耀"。
///
/// 角色级视觉：**战斗序列帧（idle 已接）、小头像家族、选人背景、能量图标与战斗能量计数器已自备**——
/// 战斗动画走 animations/paladin/<状态>/frame_*.png（仅 idle 时即默认动画，其余状态补帧即生效；
/// 无序列帧素材时回退 arts/paladin.png），小头像是 arts/paladin-小头像.png，
/// 选人背景是 arts/paladin-选人背景.png。**选人立绘（竖版大图）、休息处、
/// 商店、多人手型、音效仍然借用铁甲战士（ironclad）**。
/// 后续自备哪一张，就覆写 <see cref="PlaceholderCharacterModel"/> 对应的成员。
///
/// 金色主题已经落在**卡池/文字配色**上（见下面的 <see cref="Color"/> / <see cref="CardFrameColor"/>）：
/// 卡背、名字、地图画笔都是金色。
/// </summary>
public class Paladin : PlaceholderCharacterModel
{
    /// <summary>
    /// 占位资源前缀：铁甲战士（ironclad）。**未被下方视觉成员覆写**的角色级槽位仍借它
    /// （选人立绘、休息处、商店、多人手型、音效）。
    /// 选它的理由：圣骑士是重甲近战角色，借用铁甲战士的商店姿态不会出现气质错位；
    /// 而且 BaseLib 的默认值就是 ironclad，不覆写也得到同一结果（这里显式写出来是为了让合并时可见）。
    /// </summary>
    public override string PlaceholderID => "ironclad";

    /// <summary>角色开关：取消勾选后不在选人界面/随机角色里出现（见 CharacterToggles）。</summary>
    public override bool HideFromVanillaCharacterSelect =>
        !CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry);

    /// <summary>角色开关：取消勾选后图鉴不再显示这个角色。</summary>
    public override bool HideInCompendium =>
        !CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry);

    // ── 多人手模（2026-11-14 作者提供，424×1200，point/rock/paper/scissors 四张）──
    // 不再借用 ironclad 的多人手型。
    public override string CustomArmPointingTexturePath => "hands/paladin_point.png".ImagePath();
    public override string CustomArmRockTexturePath => "hands/paladin_rock.png".ImagePath();
    public override string CustomArmPaperTexturePath => "hands/paladin_paper.png".ImagePath();
    public override string CustomArmScissorsTexturePath => "hands/paladin_scissors.png".ImagePath();

    /// <summary>美味饼干（Yummy Cookie）的圣骑士专属贴图（128 小图 + 剪影 + 256 大图）。</summary>
    public override RelicIconData? CustomYummyCookie => new(
        "yummy_cookie_paladin.png".BigRelicImagePath(),
        "yummy_cookie_paladin.png".RelicImagePath(),
        "yummy_cookie_paladin_outline.png".RelicImagePath());

    // ───────────────────── 攻击动画与命中时机 ─────────────────────

    /// <summary>
    /// 普通攻击的**命中延迟**：引擎在 <c>CreatureCmd.TriggerAnim</c> 里 await 这个时长，
    /// 之后才「命中音效 → 命中特效 → 结算伤害」（AttackCommand.Execute 的顺序）。
    ///
    /// 圣骑士的攻击序列帧是 24 帧 @24fps：0~14 帧抡锤，**第 15 帧锤子落到最低点**，
    /// 第 16 帧起收招。取 15 / 24 = **0.625s**，让伤害、命中音效与特效正好落在锤子最低点。
    /// BaseLib 的默认值是 0.15s（≈第 4 帧，锤子还在半空）——这就是"伤害比动画早"的原因。
    /// 以后重画攻击序列时改这一个数即可（帧号 ÷ 帧率）。
    /// </summary>
    public override float AttackAnimDelay => 0.625f;

    // ───────────────────── 选人背景 / 小头像 / 地图标记 ─────────────────────
    // 2026-10-17 用户提供 arts/paladin-小头像.png：接入**小头像家族**；
    // 战斗立绘等大图仍借 ironclad（用户定稿"先借用铁甲战士"）。
    // 选人背景是独立的 <see cref="CustomCharacterSelectBg"/>，见下方。

    /// <summary>
    /// 角色选择界面的背景场景（全屏 TextureRect，`stretch_mode=6` = 等比**铺满**并裁掉多余）。
    ///
    /// 图已在 `arts/` 阶段**预合成**：主体向右偏移，头盔中心约在屏宽 60% 处；
    /// 未覆盖的区域用同图的模糊版本 + 羽化过渡填满，所以这里不需要在场景里做偏移。
    /// 换图时按同样口径重新合成（见本文件末尾/美术脚本说明），不要靠改 tscn 的 position。
    /// </summary>
    private static string CharSelectBgScenePath => $"{MainFile.ResPath}/scenes/char_select_bg_paladin.tscn";

    /// <summary>角色选择界面的背景。</summary>
    public override string CustomCharacterSelectBg => CharSelectBgScenePath;

    /// <summary>
    /// 角色图标场景（<c>Character.Icon</c>：统计页、每日挑战、运行历史的图标容器）。
    /// 与顶栏的 IconTexture 不同，它是个可缩放的 Control 场景，所以内部用 512×512 大图。
    /// </summary>
    private static string CharIconScenePath => $"{MainFile.ResPath}/scenes/char_icon_paladin.tscn";

    /// <summary>
    /// 小图标（战斗顶栏 / 先古对话 / 运行历史 / 多人大厅 / 百科筛选栏等）。
    ///
    /// ⚠️ **必须与本体同规格（88×88）**：这些槽位是**按原生尺寸**贴图、不缩放的 ——
    /// 用大图会在结算/运行历史界面上铺满整屏（吟游曾用 1254×1254 报过）。
    /// </summary>
    public override string CustomIconTexturePath => "char_select/paladin/character_icon.png".ImagePath();

    /// <summary>
    /// 小图标的剪影层：游戏会在小头像**后面**叠一层纯白 alpha 形状（由引擎自行上色）。
    /// 用于多人投票/对话气泡等。同样必须 88×88。
    /// </summary>
    public override string CustomIconOutlineTexturePath =>
        "char_select/paladin/character_icon_outline.png".ImagePath();

    /// <summary>
    /// 选人界面底部那排角色按钮里的**竖构图肖像卡**（原版角色走
    /// `packed/character_select/char_select_&lt;entry&gt;.png`）。
    ///
    /// ⚠️ 不覆写会回落到 <see cref="CustomIconTexturePath"/> 的 88×88 小头像，
    /// 被按钮拉伸成竖条（2026-11-08 之前的现象）。素材是 arts/圣骑士-肖像.png 缩到 512×768（2:3）。
    /// </summary>
    public override string CustomCharacterSelectIconPath =>
        "char_select/paladin/character_select_icon.png".ImagePath();

    /// <summary>角色图标场景（<c>Character.Icon</c>：统计页/每日挑战/运行历史等）。</summary>
    public override string CustomIconPath => CharIconScenePath;

    /// <summary>
    /// 地图标记：单人地图上的玩家标记、多人反应轮中心的标记（本体规格 128×128）。
    /// 多人模式里队友在界面上的头像走的是 <see cref="CustomIconTexturePath"/>，
    /// 这里覆盖的是地图/反应轮用的那张。
    /// </summary>
    public override string? CustomMapMarkerPath => "charui/paladin/map_marker.png".ImagePath();

    // ───────────────────────── 能量计数器（手牌左侧大球） ─────────────────────────

    /// <summary>战斗界面手牌左侧的大能量计数器场景（贴图版 NEnergyCounter）。</summary>
    private static string EnergyCounterScenePath => $"{MainFile.ResPath}/scenes/energy_counter_paladin.tscn";

    /// <summary>
    /// 战斗手牌区的大能量计数器。**不覆写就会回退到 <see cref="PlaceholderID"/> 的角色**
    /// （铁甲战士的红色能量球）。卡面费用图标的 74/24 两张由能量池的
    /// BigEnergyIconPath / TextEnergyIconPath 负责，这里是战斗内那颗大球。
    /// </summary>
    public override string CustomEnergyCounterPath => EnergyCounterScenePath;

    /// <summary>
    /// 自己把自定义场景登记进 BaseLib 的"场景转换表"（路径 → 目标引擎节点类型）。
    /// 由 <c>MainFile.Initialize()</c> 调用（照 Thief/Bard 的做法，不依赖 BaseLib 的 Preload postfix）。
    /// </summary>
    public static void RegisterCustomSceneConversions()
    {
        EnergyCounterScenePath.RegisterSceneForConversion<NEnergyCounter>();
        RestSiteScenePath.RegisterSceneForConversion<NRestSiteCharacter>();
        MerchantScenePath.RegisterSceneForConversion<NMerchantCharacter>();
    }

    // ───────────────────────── 休息处 / 商店 ─────────────────────────

    /// <summary>
    /// 休息处（篝火）立绘场景。贴图已用 <c>arts/fit_rest_site_art.py</c> 按原版口径出好：
    /// **人物 alpha 包围盒高 486px、上留白 65、下留白 12**（与瘟疫/吟游一致）——
    /// BaseLib 的休息处工厂按**贴图像素 1:1** 建 Hitbox，场景里的 scale 不生效，所以只能做在图上。
    /// </summary>
    private static string RestSiteScenePath => $"{MainFile.ResPath}/scenes/rest_site_paladin.tscn";

    /// <summary>
    /// 商店（商人）形象场景。口径与盗贼/吟游一致：人物**显示高约 542px**、脚底落在节点原点
    /// （scale = 542 / 贴图内容高；position.y = scale × (画布高/2 − 内容底边)）。
    /// </summary>
    private static string MerchantScenePath => $"{MainFile.ResPath}/scenes/merchant_paladin.tscn";

    /// <summary>商店商人形象（贴图版 NMerchantCharacter 场景）。不覆写会回退铁甲战士的商人形象。</summary>
    public override string CustomMerchantAnimPath => MerchantScenePath;

    /// <summary>休息处角色（Sprite2D 场景，工厂转 NRestSiteCharacter）。不覆写会回退铁甲战士。</summary>
    public override string CustomRestSiteAnimPath => RestSiteScenePath;

    // ───────────────────────── 战斗视觉（序列帧优先，静态立绘回退） ─────────────────────────
    // 2026-11-09：idle 序列帧已接入（PaladinSequenceAnimator 驱动；缺帧状态自动保持待机，
    // 即"默认动画"）。attack/cast/hurt/die 后续把帧放进 animations/paladin/<状态>/ 即可生效。
    // 缩放/脚底锚点/Bounds/标记点处理与盗贼/吟游的静态回退分支同源。

    /// <summary>战斗中角色立绘（透明底全身像）。路径用 MainFile.ResPath 拼，合并时只改 ModId。</summary>
    private static string StaticModelPath => $"{MainFile.ResPath}/images/skins/paladin_model.png";

    /// <summary>
    /// 战斗中角色的目标站高（像素）。基准 = 原版战斗角色（静默猎手 Bounds 高 ≈ 244）。
    /// 这张图里战锤高出头顶，按"非透明区域总高"换算会把人物压小，所以取 285 留一点补偿。
    /// **2026-11-10 上调到 320**：作者要求圣骑士比其他角色更高大（原 285 只比原版高 17%，
    /// 实机排队时仍不够显眼）；320 ≈ 原版 244 的 1.31 倍。
    /// </summary>
    private const float CharacterHeightPx = 320f;

    /// <summary>幂等标记的键（防止同一节点被重复缩放；TreeEntered 可能多次触发）。</summary>
    private const string AppliedMeta = "PaladinModScaled";

    /// <summary>
    /// 自定义战斗模型：静态立绘路线。
    /// 用贴图非透明区域测量实际像素高度再换算缩放；%Bounds 按人物本体尺寸重算
    /// （血条宽度 = Bounds.Size.X，不能拿画布尺寸乘 scale）。
    /// 序列帧接入时，把这里换成"驱动器优先、静态图回退"即可。
    /// </summary>
    public override NCreatureVisuals? CreateCustomVisuals()
    {
        // ① 序列帧路线：素材存在才走（首帧贴图即 idle 首帧，作为尺寸测量与脚底锚点的基准）。
        var sequence = PaladinSequenceAnimator.TryCreate();
        Texture2D? tex = sequence?.FirstTexture;

        // ② 回退静态立绘：无序列帧素材时。
        if (tex == null)
        {
            sequence = null;
            tex = ResourceLoader.Exists(StaticModelPath)
                ? ResourceLoader.Load<Texture2D>(StaticModelPath)
                : null;
        }

        if (tex == null)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 立绘缺失（{StaticModelPath}），回退占位模型 {PlaceholderID}");
            return null;
        }

        var visuals = NodeFactory<NCreatureVisuals>.CreateFromResource(tex);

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
                // 把"脚底中点"对齐到节点原点（原版角色以脚为基准站位）。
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
                // factory 把 Visuals 定位在原始像素坐标 (0, -H/2)——必须同步缩放。
                body.Position *= scale;
            }

            // 序列帧：绑定工厂生成的 %Visuals(Sprite2D)，由驱动器逐帧改它的贴图。
            // 必须在上面算完 Scale/Position **之后**绑定——驱动器要拿这份"基准位置/缩放"
            // 反推参考状态的脚底锚点（以后 die 等异画布状态要用）。**不替换节点**。
            if (sequence != null)
            {
                if (body is Sprite2D bodySprite)
                {
                    sequence.BindTo(bodySprite);
                    visuals.AddChild(sequence);
                    AttachDeathWaitAnimPlayer(visuals);
                }
                else
                {
                    MainFile.Logger.Warn(
                        $"[{MainFile.ModId}] %Visuals 不是 Sprite2D（{body.GetType().Name}），序列帧驱动器未挂载");
                }
            }
        }

        Vector2 bodySizePx = measured
            ? new Vector2(used.Size.X, used.Size.Y)
            : tex.GetSize();

        ApplyScaleToFactoryNodes(visuals, scale, bodySizePx);
        EnsureEngineMarkers(visuals);
        visuals.TreeEntered += () =>
        {
            ApplyScaleToFactoryNodes(visuals, scale, bodySizePx);
            EnsureEngineMarkers(visuals);
        };

        return visuals;
    }

    /// <summary>
    /// 死亡动画等待时长 = die 素材实际时长（帧数 ÷ 24fps）。
    /// **没有 die 素材时退回 BaseLib 默认值（1.5s）**，保持接入序列帧以前的死亡停顿手感；
    /// 后续补上 die 帧后自动改用素材时长。
    /// </summary>
    public override float DeathAnimTime
    {
        get
        {
            float duration = PaladinSequenceAnimator.ProbeStateDuration(PaladinSequenceAnimator.StateDie);
            return duration > 0f ? duration : base.DeathAnimTime;
        }
    }

    /// <summary>
    /// 挂一个只承担「死亡等待计时」的空 AnimationPlayer。
    ///
    /// 背景：非 Spine 角色的 <c>NCreature.AnimDie</c> 里没有任何等待，死亡的那一帧就
    /// 直接切去结算界面，序列帧 die 根本来不及播（玩家看到的是"卡一下、人物就没了"）。
    /// BaseLib 的 <c>CustomAnimationPatch</c> 在 AnimDie 开头会调
    /// <c>CustomAnimation.PlayCustomAnimation("Dead","Die","die")</c>：只要能在角色节点里
    /// 找到带这些动画名的 AnimationPlayer / AnimationTree / AnimatedSprite2D，就按角色的
    /// <see cref="DeathAnimTime"/> 等待一段再继续。
    ///
    /// 所以这里放一个**无轨道、只定义时长**的 AnimationPlayer（时长 = die 素材 48 帧 ÷ 24fps ≈ 2s）。
    /// 画面仍由 <see cref="PaladinSequenceAnimator"/> 逐帧驱动，两者互不干扰。
    /// </summary>
    private static void AttachDeathWaitAnimPlayer(NCreatureVisuals visuals)
    {
        float length = PaladinSequenceAnimator.ProbeStateDuration(PaladinSequenceAnimator.StateDie);
        if (length <= 0f)
        {
            return;
        }

        var player = new AnimationPlayer { Name = "PaladinDeathWaitAnimPlayer" };
        var library = new AnimationLibrary();
        foreach (string animName in new[] { "Dead", "Die", "die" })
        {
            library.AddAnimation(animName, new Godot.Animation { Length = length });
        }

        player.AddAnimationLibrary("", library);
        visuals.AddChild(player);
    }

    /// <summary>
    /// 把工厂按原始画布像素创建的几何换算到缩放后的空间（幂等）：
    /// 所有 Marker2D 子节点 Position *= scale；%Bounds 按人物本体尺寸重算。
    /// </summary>
    private static void ApplyScaleToFactoryNodes(NCreatureVisuals visuals, float scale, Vector2 bodySizePx)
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
            // 血条宽度 = Bounds.Size.X。按"人物本体"而不是整张画布重算（同盗贼/吟游）。
            Vector2 bodyWorld = bodySizePx * 1.1f * scale;
            bounds.Size = bodyWorld;
            bounds.Position = new Vector2(-bodyWorld.X * 0.5f, -bodyWorld.Y);
            bounds.SetMeta(AppliedMeta, true);
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] %Bounds 重算为 {bodyWorld}（本体 {bodySizePx}px × 1.1 × scale {scale:F4}）");
        }
    }

    /// <summary>把引擎期望的两个唯一名标记点摆到原版比例的位置（不存在则先建）。</summary>
    private static void EnsureEngineMarkers(NCreatureVisuals visuals)
    {
        SetMarker(visuals, "CenterPos", new Vector2(0f, -0.60f * CharacterHeightPx));
        SetMarker(visuals, "IntentPos", new Vector2(0f, -1.24f * CharacterHeightPx));
    }

    /// <summary>先按唯一名找，再按普通子节点名找（未入树时唯一名可能尚未注册）。</summary>
    private static Node? FindDirect(NCreatureVisuals visuals, string name)
        => visuals.GetNodeOrNull(name) ?? visuals.GetNodeOrNull("%" + name);

    /// <summary>把标记点摆到指定位置：已存在就改位置，不存在才新建（必须无条件设置，见盗贼注释）。</summary>
    private static void SetMarker(NCreatureVisuals visuals, string uniqueName, Vector2 position)
    {
        if (FindDirect(visuals, uniqueName) is Marker2D existing)
        {
            if (existing.Position != position)
            {
                MainFile.Logger.Info(
                    $"[{MainFile.ModId}] 标记点 %{uniqueName} 由 {existing.Position} 校正为 {position}（原版比例）");
                existing.Position = position;
            }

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

    /// <summary>角色 id（即本地化 key 的类名部分，如 STS2MOD-PALADIN.title）。</summary>
    public const string CharacterId = "Paladin";

    // ───────────────────────── 配色（金色主题） ─────────────────────────
    // 取自 arts/paladin.png：白金铠甲 + 金色日轮纹章。所有颜色都以"金"为轴心，
    // 但明暗档位不同——名字要亮、卡背要够亮以保住 shader 的明暗层次、地图画笔要深。

    /// <summary>
    /// 角色主色（名字/文字）：亮金。比卡背亮一档，保证在深色背景上读得清。
    /// </summary>
    public static readonly Color Color = new("e8c86a");

    /// <summary>
    /// 卡背 / 牌库小卡图标 / 遗物池·药水池边框色：**淡金色**（浅暖金 `#f6ebcc`）。
    ///
    /// 卡框实际由卡池覆写的 H/S/V 决定（见 <see cref="PaladinCardPool"/>）：
    ///   · **H = 0.105**：金色暖色相；
    ///   · **S = 0.20**：淡金——比白金（0.16）多一点金气，又不到奶油金（0.23）；
    ///   · **V = 1.95**：亮度收一档，避免之前 2.5 的刺眼感。
    /// 想更金升 S（0.23~0.26），想更白降 S（0.14~0.16）；亮度只动 V。
    /// </summary>
    public static readonly Color CardFrameColor = new("f6ebcc");

    /// <summary>
    /// 地图上拖路径时那道画笔的颜色。本体默认是 <c>Colors.Black</c>，暗色地图上几乎看不见；
    /// 这里取深金（暗金），既能和卡背同族、又能压住亮度保证可见。
    /// </summary>
    public static readonly Color MapPenColor = new("b8860b");

    /// <inheritdoc cref="MapPenColor"/>
    public override Color MapDrawingColor => MapPenColor;

    /// <summary>联机时画给队友看的目标线颜色：同族更亮一档的浅金。</summary>
    public static readonly Color TargetingLineColor = new("f0d888");

    /// <inheritdoc cref="TargetingLineColor"/>
    public override Color RemoteTargetingLineColor => TargetingLineColor;

    /// <summary>名字颜色。</summary>
    public override Color NameColor => Color;

    /// <summary>
    /// 战斗内能量计数器数字的**描边色**。
    ///
    /// 本体默认值是 <c>#0000000D</c>（黑色、透明度只有 5%，等于没有描边），
    /// 原版五个角色都各自覆盖成深色；圣骑士走 <see cref="PlaceholderCharacterModel"/>，
    /// 没有覆盖 → 白色数字压在浅金色宝石上几乎看不清（2026-11-09 反馈）。
    /// 这里给深棕金，既贴金色主题又保证对比度。
    /// </summary>
    public override Color EnergyLabelOutlineColor => new("2b1a05");

    /// <summary>
    /// 语法性别（只影响本地化里的代词选择）。沿用瘟疫/吟游/盗贼的取值；
    /// 要改的话记得**同时改 characters.json 的 pronounObject / possessiveAdjective /
    /// pronounPossessive / pronounSubject 四条**，否则代词会和这里的取值打架。
    /// </summary>
    public override CharacterGender Gender => CharacterGender.Masculine;

    /// <summary>
    /// 起始生命。圣骑士是重甲/格挡定位，取 85（2026-11-07 作者指定；铁甲战士 80、
    /// 静默猎手 70、摄政王 75）。荣耀靠"格挡承伤"积累，血量高一点能多吃几次没挡干净的攻击。
    /// </summary>
    public override int StartingHp => 85;

    /// <summary>
    /// 起始卡组（设计稿 cards_paladin.md）：4 打击 + 4 防御 + 未竟之路 + 初阶光环 = 10 张。
    /// 未竟之路是第二张初始牌（誓言/任务牌），按战斗结束时的荣耀方向分叉。
    /// 初阶光环（内部 Retribution）是初始光环，回合开始二选一。
    /// </summary>
    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikePaladin>(), ModelDb.Card<StrikePaladin>(),
        ModelDb.Card<StrikePaladin>(), ModelDb.Card<StrikePaladin>(),
        ModelDb.Card<DefendPaladin>(), ModelDb.Card<DefendPaladin>(),
        ModelDb.Card<DefendPaladin>(), ModelDb.Card<DefendPaladin>(),
        ModelDb.Card<UnfinishedPath>(),
        ModelDb.Card<Retribution>()
    ];

    /// <summary>
    /// 起始遗物：十字吊坠（<see cref="CrossPendant"/>，Starter 稀有度）。
    /// 2026-11-02 重构后：**格挡住伤害时获得等量荣耀；失去生命值时失去等量荣耀**（被动，无开战爆发）。
    ///
    /// ⚠️ **这里不能返回空列表**——空列表会让角色在选人界面点不下去：
    /// <c>NCharacterSelectScreen</c> 更新角色信息面板时**无保护地取下标 0**
    /// （已反编译核实 0.107.1）。空集合 → 点圣骑士的瞬间 IndexOutOfRangeException。
    /// Starter 不进任何奖励桶，只能在这里显式挂载。
    /// </summary>
    public override IReadOnlyList<RelicModel> StartingRelics => [ModelDb.Relic<CrossPendant>()];

    // 三个专属池
    public override CardPoolModel CardPool => ModelDb.CardPool<PaladinCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<PaladinRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<PaladinPotionPool>();
}
