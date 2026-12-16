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
using StS2Mod.ScholarCode.Cards;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ScholarCode.Relics;
using StS2Mod.ThiefCode.Config;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Character;

/// <summary>
/// 学者（The Scholar）——独立模组 ScholarMod 的角色骨架。
///
/// 注册方式：构造时会调 CustomContentDictionary.AddCharacter(this)，
/// 而游戏 ModelDb.Init 会自动实例化所有 mod 的模型类型，因此无需手动注册。
///
/// 命名空间刻意是 StS2Mod.ScholarCode 而非 ScholarMod.*：BaseLib 的模型 ID 前缀取自
/// 命名空间第一段，所以本角色的 ID 是 STS2MOD-SCHOLAR，与瘟疫医生/吟游诗人/盗贼/圣骑士同前缀。
/// 将来合并进 StS2Mod 工程时命名空间一个字都不用改，存档/解锁数据无缝。
///
/// **当前进度**：设计稿第一版（2026-11-22）已落地——四个关键词（法术/枯竭/智慧/守藏）、
/// 起始卡组 4 打击 + 4 防御 + 1 魔弹术、起始遗物「学徒典籍」。
/// 卡池仍全是 Basic 卡 ⇒ **战斗胜利的奖励界面会卡死**、**进商店房间会抛异常**（已知状态）。
///
/// 美术：**战斗立绘走静态图**（arts/scholar.png → images/skins/scholar_model.png），
/// 小头像家族 / 选人背景 / 选人竖版肖像 / 地图标记 / **选人音效**已自备
/// （音效由 Arts 里的翻书声经 arts/make_select_sfx.py 转出，见 <see cref="CharacterSelectSfx"/>）。
/// **休息处 / 商店 / 战斗能量球**已自备（2026-11-29）、**多人手模**已自备（2026-11-30）；
/// **攻击/施法/死亡音效仍借 PlaceholderID 指定的角色（静默猎手）**；
/// 自备哪一张就覆写对应成员，不需要一次性全做。
/// </summary>
public class Scholar : PlaceholderCharacterModel
{
    /// <summary>
    /// 占位资源前缀：静默猎手（silent）。尚未自备的角色级视觉资源全部借它。
    /// 选它而不是铁甲战士的理由：长袍/兜帽的剪影与女性手型更贴学者，
    /// 与瘟疫医生同一口径（吟游借的是 defect）。
    /// </summary>
    public override string PlaceholderID => "silent";

    /// <summary>角色开关：取消勾选后不在选人界面/随机角色里出现（见 CharacterToggles）。</summary>
    public override bool HideFromVanillaCharacterSelect =>
        !CharacterToggles.IsEnabled(CharacterToggles.ScholarEntry);

    /// <summary>角色开关：取消勾选后图鉴不再显示这个角色。</summary>
    public override bool HideInCompendium =>
        !CharacterToggles.IsEnabled(CharacterToggles.ScholarEntry);

    /// <summary>
    /// **开场黑屏转场动画**（开局/读档进游戏时 `NGame.Transition.FadeOut` 用的角色专属转场材质）：
    /// 借**亡灵契约师**（Necrobinder）的 `necrobinder_transition_mat.tres`（2026-11-30 作者指定）。
    /// 不覆写会跟随 <see cref="PlaceholderID"/>（silent = 静默猎手）。
    /// </summary>
    public override string CustomCharacterSelectTransitionPath =>
        "res://materials/transitions/necrobinder_transition_mat.tres";

    /// <summary>
    /// 与上面转场配套的**音效**：直接照抄本体 Necrobinder——它自己把
    /// `CharacterTransitionSfx` override 成铁甲战士的 `wipe_ironclad`（不用 `wipe_necrobinder`）。
    /// 不覆写会跟随 <see cref="PlaceholderID"/>（silent 的 `wipe_silent`）。
    /// </summary>
    public override string CharacterTransitionSfx => "event:/sfx/ui/wipe_ironclad";

    /// <summary>
    /// 选人界面音效：一段**翻书声**（用户 2026-11-21 指定的素材）。
    ///
    /// 这里指回**本角色自己的**事件路径；该事件在本体 FMOD bank 里并不存在，
    /// 所以它只是给 <see cref="StS2Mod.StS2ModCode.Patches.CharacterSfxPatch"/> 一个可识别的落点——
    /// 补丁会把它换成 <c>res://StS2Mod/sounds/scholar_select.wav</c>。
    /// 不覆写就会听见**静默猎手**的选人音效（本角色 PlaceholderID = silent）。
    ///
    /// 素材与加工口径：<c>翻书音效_耳聆网_[声音ID：32070].mp3</c>（0.76 秒 / 22.05k 单声道 /
    /// 峰值 -15 dBFS）→ <c>arts/make_select_sfx.py --lead 0.2 --end auto --gain 18 --release 100</c>。
    /// 抬 +18 dB 是必须的：原素材 A 计权比既有三条角色音效低约 19 dB，不抬几乎听不见；
    /// 限幅吃掉 3.6 dB 后成品 A 计权 -22.9 dB（瘟疫医生 -20.4 / 盗贼 -19.5 / 吟游 -24.3），落在中间。
    /// </summary>
    public override string CharacterSelectSfx =>
        $"event:/sfx/characters/{Id.Entry.ToLowerInvariant()}/{Id.Entry.ToLowerInvariant()}_select";

    /// <summary>
    /// **攻击音效借用本体「故障机器人」（Defect）的**（2026-12-02 作者要求）。
    ///
    /// BaseLib 的 <c>CustomAttackSfx</c>：非 null 时经它自带的 prefix 直接作为
    /// <c>AttackSfx</c> 返回（`BaseLib.Abstracts.AttackSfx`）；null 时会拼成本角色 id 的路径
    /// （`event:/sfx/characters/sts2mod-scholar/..._attack` —— FMOD bank 里不存在 → 静音，
    /// 除非 CharacterSfxPatch 找得到 `sounds/scholar_attack.wav`）。
    /// 故障机器人的该事件本体自带，路径与 `CharacterModel.AttackSfx` 的公式一致。
    /// 选人音效仍走自备 wav；施法/死亡音效不受影响。
    /// </summary>
    public override string CustomAttackSfx => "event:/sfx/characters/defect/defect_attack";

    /// <summary>角色 id（即本地化 key 的类名部分，如 STS2MOD-SCHOLAR.title）。</summary>
    public const string CharacterId = "Scholar";

    // ───────────────────── 选人背景 / 肖像 / 小头像 / 地图标记 ─────────────────────

    /// <summary>
    /// 角色选择界面的背景场景（全屏 TextureRect，`stretch_mode=6` = 等比**铺满**并裁掉多余）。
    ///
    /// 图是 arts/scholar-background.png 原样接入（1817×866 = 2.098）。容器是 2560×1200 = 2.133，
    /// cover 只会裁掉竖向约 1.6%，**不做模糊底/羽化/补边**（照圣骑士 2026-11-08 最终口径）。
    /// 换图时按同一比例出图即可，不要靠改 tscn 的 position 去挪构图。
    /// </summary>
    private static string CharSelectBgScenePath => $"{MainFile.ResPath}/scenes/char_select_bg_scholar.tscn";

    /// <inheritdoc cref="CharSelectBgScenePath"/>
    public override string CustomCharacterSelectBg => CharSelectBgScenePath;

    /// <summary>
    /// 角色选择界面底部那排角色按钮里的**竖构图肖像卡**（原版角色走
    /// `packed/character_select/char_select_&lt;entry&gt;.png`）。
    ///
    /// ⚠️ 不覆写会回落到 <see cref="CustomIconTexturePath"/> 的 88×88 小头像，
    /// 被按钮拉伸成竖条。素材是 arts/scholar-肖像.png 居中裁 2:3 后缩到 512×768。
    /// </summary>
    public override string CustomCharacterSelectIconPath =>
        "char_select/scholar/character_select_icon.png".ImagePath();

    /// <summary>
    /// 小图标（战斗顶栏 / 先古对话 / 运行历史 / 多人大厅 / 百科筛选栏等）。
    ///
    /// ⚠️ **必须与本体同规格（88×88）**：这些槽位是**按原生尺寸**贴图、不缩放的 ——
    /// 用大图会在结算/运行历史界面上铺满整屏（吟游曾用 1254×1254 报过）。
    /// </summary>
    public override string CustomIconTexturePath => "char_select/scholar/character_icon.png".ImagePath();

    /// <summary>
    /// 小图标的剪影层：游戏会在小头像**后面**叠一层纯白 alpha 形状（由引擎自行上色）。
    /// 用于多人投票/对话气泡等。同样必须 88×88。
    /// </summary>
    public override string CustomIconOutlineTexturePath =>
        "char_select/scholar/character_icon_outline.png".ImagePath();

    /// <summary>
    /// 角色图标场景（<c>Character.Icon</c>：统计页、每日挑战、运行历史的图标容器）。
    /// 与顶栏的 IconTexture 不同，它是个可缩放的 Control 场景，所以内部用 512×512 大图。
    /// </summary>
    private static string CharIconScenePath => $"{MainFile.ResPath}/scenes/char_icon_scholar.tscn";

    /// <inheritdoc cref="CharIconScenePath"/>
    public override string CustomIconPath => CharIconScenePath;

    /// <summary>
    /// 地图标记：单人地图上的玩家标记、多人反应轮中心的标记（本体规格 128×128）。
    /// 多人模式里队友在界面上的头像走的是 <see cref="CustomIconTexturePath"/>，
    /// 这里覆盖的是地图/反应轮用的那张。
    /// </summary>
    public override string? CustomMapMarkerPath => "charui/scholar/map_marker.png".ImagePath();

    // ───────────────────────── 多人手模（宝箱选遗物 / 猜拳） ─────────────────────────

    // 四人以上界面里每位玩家有一个「手 + 手臂」光标（NHandImageCollection，单人不出）。
    // 游戏按固定 383×1072 的 TextureRect（KEEP_ASPECT_CENTERED）+ 硬编码 pivot 摆图，
    // 所以贴图必须是 **424×1200**（比例 ≈0.353）；素材见 arts/学者-{指,拳头,布,剪刀}.png
    // → images/hands/scholar_{point,rock,paper,scissors}.png（等比缩到 424×1200）。
    // 不覆写会回退到 PlaceholderID（静默猎手）的手。

    public override string CustomArmPointingTexturePath => "hands/scholar_point.png".ImagePath();

    public override string CustomArmRockTexturePath => "hands/scholar_rock.png".ImagePath();

    public override string CustomArmPaperTexturePath => "hands/scholar_paper.png".ImagePath();

    public override string CustomArmScissorsTexturePath => "hands/scholar_scissors.png".ImagePath();

    /// <summary>美味饼干（Yummy Cookie）的学者专属贴图（128 小图 + 剪影 + 256 大图）。</summary>
    public override RelicIconData? CustomYummyCookie => new(
        "yummy_cookie_scholar.png".BigRelicImagePath(),
        "yummy_cookie_scholar.png".RelicImagePath(),
        "yummy_cookie_scholar_outline.png".RelicImagePath());

    // ───────────────────────── 能量计数器（手牌左侧大球） ─────────────────────────

    /// <summary>战斗界面手牌左侧的大能量计数器场景（贴图版 NEnergyCounter）。</summary>
    private static string EnergyCounterScenePath => $"{MainFile.ResPath}/scenes/energy_counter_scholar.tscn";

    /// <summary>
    /// 战斗手牌区的大能量计数器。**不覆写就会回退到 <see cref="PlaceholderID"/> 的角色**
    /// （静默猎手的绿色能量球）。卡面费用图标的 74/24 两张由能量池的
    /// BigEnergyIconPath / TextEnergyIconPath 负责，这里是战斗内那颗大球。
    ///
    /// 图与卡面同源：本体无色牌的能量球 → 紫色梯度 → `charui/scholar/energy_counter.png`。
    /// </summary>
    public override string CustomEnergyCounterPath => EnergyCounterScenePath;

    /// <summary>
    /// 把自定义场景登记进 BaseLib 的"场景转换表"（路径 → 目标引擎节点类型）。
    /// 由 <c>MainFile.Initialize()</c> 调用（照圣骑士/盗贼的做法，不依赖 BaseLib 的 Preload postfix）。
    /// </summary>
    public static void RegisterCustomSceneConversions()
    {
        EnergyCounterScenePath.RegisterSceneForConversion<NEnergyCounter>();
        RestSiteScenePath.RegisterSceneForConversion<NRestSiteCharacter>();
        MerchantScenePath.RegisterSceneForConversion<NMerchantCharacter>();
    }

    // ───────────────────────── 休息处 / 商店 ─────────────────────────

    /// <summary>休息处（篝火）立绘场景：席地而坐、捧着法杖的学者（2026-11-29 美术接入）。</summary>
    private static string RestSiteScenePath => $"{MainFile.ResPath}/scenes/rest_site_scholar.tscn";

    /// <summary>商店（商人）形象场景：坐在书堆上翻书的学者（2026-11-29 美术接入）。</summary>
    private static string MerchantScenePath => $"{MainFile.ResPath}/scenes/merchant_scholar.tscn";

    /// <summary>
    /// 休息处角色：BaseLib 的 <c>NRestSiteCharacterFactory</c> 会把这个场景转成 NRestSiteCharacter，
    /// 并按 **PNG 像素尺寸**生成 Hitbox（源节点的 scale 不生效，所以图像要先按原版尺度出好——
    /// 本模组的 rest_site.png 已用 <c>arts/fit_rest_site_art.py</c> 归一：人物高 486、上留白 65、下留白 12）。
    /// 不覆写会回退 <see cref="PlaceholderID"/> 指定角色的休息姿态。
    /// </summary>
    public override string CustomRestSiteAnimPath => RestSiteScenePath;

    /// <summary>
    /// 商店商人形象：贴图版 NMerchantCharacter 场景（自己挂游戏脚本 + 单根 Sprite2D）。
    /// 口径与吟游/圣骑士/盗贼一致：人物**显示高约 542px**、脚底落在节点原点
    /// （scale = 542 / 贴图内容高；position.y = scale × (画布高/2 − 内容底边)，见 tscn）。
    /// 不覆写会回退 <see cref="PlaceholderID"/> 指定角色的商人形象。
    /// </summary>
    public override string CustomMerchantAnimPath => MerchantScenePath;

    // ───────────────────────── 战斗视觉（序列帧优先，静态立绘回退） ─────────────────────────

    /// <summary>战斗中角色立绘（透明底全身像）。路径用 MainFile.ResPath 拼，合并时只改 ModId。</summary>
    private static string StaticModelPath => $"{MainFile.ResPath}/images/skins/scholar_model.png";

    /// <summary>
    /// 战斗中角色的目标站高（像素）。基准 = 原版战斗角色（静默猎手 Bounds 高 ≈ 244）。
    /// 这张图是**坐在巨书上、一条腿垂下来**的坐姿，按"非透明区域总高"换算会把人物压小；
    /// 先取 300（≈ 原版的 1.23 倍），实机看效果再调这一个数。
    /// </summary>
    private const float CharacterHeightPx = 300f;

    /// <summary>
    /// **浮空抬升**（世界像素，正数 = 整体上移）。脚底原本对齐节点原点，这里再抬高一点，
    /// 让坐在书上的学者看起来是"悬停"而不是盘腿落地。
    ///
    /// ⚠️ 只抬 **NCreatureVisuals 内部**的节点（%Visuals / %Bounds / %CenterPos / %IntentPos），
    /// **不要**去改 `NCreatureVisuals.Position` 本身——引擎的 `NCreature.AnimShake()` 会把
    /// `Visuals.Position` 清零重抖，抬外层会在每次受击时"掉回地面"。
    /// 血条（%Bounds）与伤害数字/意图落点都挂在内部，所以会跟着一起抬，不会错位。
    /// </summary>
    private const float FloatLiftPx = 45f;

    /// <summary>幂等标记的键（防止同一节点被重复缩放；TreeEntered 可能多次触发）。</summary>
    private const string AppliedMeta = "ScholarModScaled";

    /// <summary>
    /// 普通攻击的**命中延迟**（秒）：引擎在 `CreatureCmd.TriggerAnim` 里 await 这个时长，
    /// 之后才「命中音效 → 伤害数字 → 结算伤害」（AttackCommand.Execute 的顺序）。
    ///
    /// 配合 48fps 攻击序列，默认在第 29 帧附近命中。
    /// </summary>
    public override float AttackAnimDelay => 0.6f;

    /// <summary>
    /// 死亡动画时长：有 die 序列帧就按「帧数 ÷ 24fps」等，否则用本体默认。
    /// 目前还没 die 素材 → 走 base；等美术补帧后自动生效。
    /// </summary>
    public override float DeathAnimTime
    {
        get
        {
            float duration = StS2Mod.ScholarCode.Animation.ScholarSequenceAnimator
                .ProbeStateDuration(StS2Mod.ScholarCode.Animation.ScholarSequenceAnimator.StateDie);
            return duration > 0f ? duration : base.DeathAnimTime;
        }
    }

    /// <summary>
    /// 自定义战斗模型：**序列帧优先、静态立绘回退**。
    /// 用贴图非透明区域测量实际像素高度再换算缩放；%Bounds 按人物本体尺寸重算
    /// （血条宽度 = Bounds.Size.X，不能拿画布尺寸乘 scale）。
    ///
    /// 序列帧（2026-11-23 三态）：`animations/scholar/{idle,attack,hurt}/frame_*.png`
    /// （idle 43 帧 / attack 48 / hurt 48 @24fps），由
    /// <see cref="StS2Mod.ScholarCode.Animation.ScholarSequenceAnimator"/> 驱动；
    /// **idle 首帧**贴图同时充当缩放/脚底锚点基准。attack 素材比例偏小、地面线偏高，
    /// 由驱动器的锚点/比例覆写补偿（见 `ScholarSequenceAnimator` 的覆写表）。
    /// 必须在算完 Scale/Position **之后** BindTo 到 %Visuals（驱动器只改贴图，不换节点）。
    /// </summary>
    public override NCreatureVisuals? CreateCustomVisuals()
    {
        // ① 序列帧优先：素材存在才走（首帧贴图即 idle 首帧）。
        var sequence = StS2Mod.ScholarCode.Animation.ScholarSequenceAnimator.TryCreate();
        Texture2D? tex = sequence?.FirstTexture;

        // ② 回退静态立绘。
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
                    -(feetY - imgH / 2f) * scale - FloatLiftPx);
            }
            else
            {
                // factory 把 Visuals 定位在原始像素坐标 (0, -H/2)——必须同步缩放。
                body.Position *= scale;
            }

            // 序列帧：绑定工厂生成的 %Visuals(Sprite2D)，由驱动器逐帧改它的贴图。
            // 必须在上面算完 Scale/Position **之后**绑定（驱动器只换 Texture，不换节点）。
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
            // 血条宽度 = Bounds.Size.X。按"人物本体"而不是整张画布重算。
            // Y 跟着 FloatLiftPx 一起抬，否则人物浮空后血条会压到头顶。
            Vector2 bodyWorld = bodySizePx * 1.1f * scale;
            bounds.Size = bodyWorld;
            bounds.Position = new Vector2(-bodyWorld.X * 0.5f, -bodyWorld.Y - FloatLiftPx);
            bounds.SetMeta(AppliedMeta, true);
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] %Bounds 重算为 {bodyWorld}（本体 {bodySizePx}px × 1.1 × scale {scale:F4}）");
        }
    }

    /// <summary>把引擎期望的两个唯一名标记点摆到原版比例的位置（不存在则先建）。</summary>
    private static void EnsureEngineMarkers(NCreatureVisuals visuals)
    {
        // 伤害数字落点 / 敌人意图箭头跟着浮空一起抬。
        SetMarker(visuals, "CenterPos", new Vector2(0f, -0.60f * CharacterHeightPx - FloatLiftPx));
        SetMarker(visuals, "IntentPos", new Vector2(0f, -1.24f * CharacterHeightPx - FloatLiftPx));
    }

    /// <summary>先按唯一名找，再按普通子节点名找（未入树时唯一名可能尚未注册）。</summary>
    private static Node? FindDirect(NCreatureVisuals visuals, string name)
        => visuals.GetNodeOrNull(name) ?? visuals.GetNodeOrNull("%" + name);

    /// <summary>把标记点摆到指定位置：已存在就改位置，不存在才新建（必须无条件设置）。</summary>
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

    // ───────────────────────── 配色（紫罗兰主题） ─────────────────────────
    // 取自 arts/scholar.png：紫袍 + 银白发 + 金色星环饰件。主色调走紫，金色留给遗物/关键词高亮。

    /// <summary>角色主色（名字/文字）：亮紫。保证在深色背景上读得清。</summary>
    public static readonly Color Color = new("cbb3e6");

    /// <summary>卡背 / 牌库小卡图标 / 遗物池·药水池边框色：淡紫（#b9a0d9）。</summary>
    public static readonly Color CardFrameColor = new("b9a0d9");

    /// <summary>地图上拖路径时那道画笔的颜色（本体默认黑色，暗色地图上几乎看不见）。</summary>
    public static readonly Color MapPenColor = new("6b4a8f");

    /// <inheritdoc cref="MapPenColor"/>
    public override Color MapDrawingColor => MapPenColor;

    /// <summary>联机时画给队友看的目标线颜色：同族更亮一档的浅紫。</summary>
    public static readonly Color TargetingLineColor = new("d8c0f0");

    /// <inheritdoc cref="TargetingLineColor"/>
    public override Color RemoteTargetingLineColor => TargetingLineColor;

    /// <summary>名字颜色。</summary>
    public override Color NameColor => Color;

    /// <summary>
    /// 战斗内能量计数器数字的**描边色**。本体默认是近乎透明的黑（等于没有描边），
    /// 原版五个角色都各自覆盖成深色；这里取深紫黑，既贴主题又保证对比度。
    /// </summary>
    public override Color EnergyLabelOutlineColor => new("241033");

    /// <summary>
    /// 语法性别（只影响本地化里的代词选择）。立绘是女性学者 → Feminine。
    /// 要改的话记得**同时改 characters.json 的 pronounObject / possessiveAdjective /
    /// pronounPossessive / pronounSubject 四条**，否则代词会和这里的取值打架。
    /// </summary>
    public override CharacterGender Gender => CharacterGender.Feminine;

    /// <summary>
    /// 起始生命。学者是后排施法/读书定位，取 70（与静默猎手/吟游诗人同档；
    /// 铁甲战士 80、圣骑士 85）。等设计稿出来再定。
    /// </summary>
    public override int StartingHp => 70;

    /// <summary>
    /// 起始卡组（设计稿 2026-11-22）：4 打击 + 4 防御 + 1 魔弹术 = 9 张。
    ///
    /// ⚠️ 卡池里仍然**没有任何非 Basic 卡**（魔弹术也是 Basic），所以战斗胜利奖励界面与商店
    /// 依旧不可用——这是骨架期的已知状态，等卡池铺开自然解除。
    /// </summary>
    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikeScholar>(), ModelDb.Card<StrikeScholar>(),
        ModelDb.Card<StrikeScholar>(), ModelDb.Card<StrikeScholar>(),
        ModelDb.Card<DefendScholar>(), ModelDb.Card<DefendScholar>(),
        ModelDb.Card<DefendScholar>(), ModelDb.Card<DefendScholar>(),
        ModelDb.Card<MagicMissile>(),
        ModelDb.Card<MagicStone>()
    ];

    /// <summary>
    /// 起始遗物：学徒典籍（<see cref="ApprenticeTome"/>，Starter 稀有度）——
    /// 每场战斗开始时将 1 张「书签」加入手牌。
    ///
    /// ⚠️ **这里不能返回空列表**——空列表会让角色在选人界面点不下去：
    /// <c>NCharacterSelectScreen</c> 更新角色信息面板时**无保护地取下标 0**。空集合 → 点学者的瞬间
    /// IndexOutOfRangeException。Starter 不进任何奖励桶，只能在这里显式挂载。
    /// </summary>
    public override IReadOnlyList<RelicModel> StartingRelics => [ModelDb.Relic<ApprenticeTome>()];

    // 三个专属池
    public override CardPoolModel CardPool => ModelDb.CardPool<ScholarCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<ScholarRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<ScholarPotionPool>();
}
