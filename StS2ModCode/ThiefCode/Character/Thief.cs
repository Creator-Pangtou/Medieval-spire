using System.Collections.Generic;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using BaseLib.Utils.NodeFactories;
using StS2Mod.StS2ModCode.Extensions;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Models.Relics;
using StS2Mod.ThiefCode.Animation;
using StS2Mod.ThiefCode.Cards;
using StS2Mod.ThiefCode.Relics;
using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.ThiefCode.Character;

/// <summary>
/// 盗贼（Thief）——独立模组 ThiefMod 的角色骨架。
///
/// 注册方式：构造时会调 CustomContentDictionary.AddCharacter(this)，
/// 而游戏 ModelDb.Init 会自动实例化所有 mod 的模型类型，因此无需手动注册。
///
/// 命名空间刻意是 StS2Mod.ThiefCode 而非 ThiefMod.*：BaseLib 的模型 ID 前缀取自
/// 命名空间第一段，所以本角色的 ID 是 STS2MOD-THIEF，与瘟疫医生/吟游诗人同前缀。
/// 将来合并进 StS2Mod 工程时命名空间一个字都不用改，存档/解锁数据无缝。
///
/// **本轮是骨架**：只有 打击/防御 两张 Basic 卡、没有起始遗物、没有关键词机制实现
/// （四个关键词已在 Keywords/ThiefKeywords.cs 声明好，留给下一轮铺卡）。
/// 已知后果：奖励池里非 Basic 卡不足 3 张，**战斗胜利的奖励界面会卡死**（已与用户确认接受）。
///
/// 美术：战斗视觉走序列帧路线（非 Spine）——素材放 animations/thief/&lt;状态&gt;/frame_*.png 即生效，
/// 由 Animation/ThiefSequenceAnimator 驱动；缺素材时回退静态立绘
/// （arts/thief.png → images/skins/model.png）。
/// **其余角色级视觉（选人立绘/背景、顶栏图标+剪影、能量计数器、休息处、商店、地图标记、
/// 多人手型、过渡材质）本轮全部借用 PlaceholderID 指定的角色（静默猎手）**；
/// （选人音效已自备，见 <see cref="CharacterSelectSfx"/>；攻击/施法/死亡三条仍借占位角色。）
/// 自备哪张就覆写对应成员即可逐个替换，不需要一次性全做。
/// </summary>
public class Thief : PlaceholderCharacterModel, IPremeditationCharacter
{
    /// <summary>
    /// 占位资源前缀：静默猎手（silent）。尚未自备的角色级视觉资源全部借它。
    /// 选它的理由：潜行/掠夺的气质与盗贼最贴，避免出现"盗贼长着故障机器人的脸"这种违和。
    /// 本体的这 11 组资源都已确认存在：creature_visuals/silent.tscn、char_select_silent.png、
    /// character_icon_silent{,_outline}.png、silent_energy_counter.tscn、silent_rest_site.tscn、
    /// silent_merchant.tscn、card_trail_silent.tscn、map_marker_silent.png、
    /// multiplayer_hand_silent_*.png、silent_transition_mat.tres、char_select_bg_silent.tscn。
    /// </summary>
    public const string PlaceholderCharacterId = "silent";

    /// <inheritdoc cref="PlaceholderCharacterId"/>
    public override string PlaceholderID => PlaceholderCharacterId;

    /// <summary>角色开关：取消勾选后不在选人界面/随机角色里出现（见 CharacterToggles）。</summary>
    public override bool HideFromVanillaCharacterSelect =>
        !CharacterToggles.IsEnabled(CharacterToggles.ThiefEntry);

    /// <summary>角色开关：取消勾选后图鉴不再显示这个角色。</summary>
    public override bool HideInCompendium =>
        !CharacterToggles.IsEnabled(CharacterToggles.ThiefEntry);

    // ── 多人手模（2026-11-14 作者提供，424×1200，point/rock/paper/scissors 四张）──
    // 不再借用 silent 的多人手型。
    public override string CustomArmPointingTexturePath => "hands/thief_point.png".ImagePath();
    public override string CustomArmRockTexturePath => "hands/thief_rock.png".ImagePath();
    public override string CustomArmPaperTexturePath => "hands/thief_paper.png".ImagePath();
    public override string CustomArmScissorsTexturePath => "hands/thief_scissors.png".ImagePath();

    /// <summary>美味饼干（Yummy Cookie）的盗贼专属贴图（128 小图 + 剪影 + 256 大图）。</summary>
    public override RelicIconData? CustomYummyCookie => new(
        "yummy_cookie_thief.png".BigRelicImagePath(),
        "yummy_cookie_thief.png".RelicImagePath(),
        "yummy_cookie_thief_outline.png".RelicImagePath());

    /// <summary>
    /// 选人音效（在选人界面点下这个角色的头像后播放）。
    ///
    /// **必须覆写**：BaseLib 的 <see cref="PlaceholderCharacterModel"/> 把这个属性重定向到占位角色
    /// （<c>event:/sfx/characters/{PlaceholderID}/{PlaceholderID}_select</c>）——
    /// 不覆写就会听见**静默猎手**的选人音效。
    ///
    /// 这里指回**本角色自己的**事件路径；该事件在本体 FMOD bank 里并不存在，
    /// 所以它只是给 <see cref="StS2Mod.StS2ModCode.Patches.CharacterSfxPatch"/> 一个可识别的落点——
    /// 补丁会把它换成 <c>res://StS2Mod/sounds/thief_select.wav</c>（素材由 arts/盗贼.aiff 转出；
    /// AIFF 引擎不认，见 arts/make_select_sfx.py）。
    /// 没放音频文件时该条**静音**（本体没有这条事件；不会串到别的角色，见补丁注释）。
    /// </summary>
    public override string CharacterSelectSfx =>
        $"event:/sfx/characters/{Id.Entry.ToLowerInvariant()}/{Id.Entry.ToLowerInvariant()}_select";

    /// <summary>
    /// 战斗界面**手牌左侧**那个大能量计数器（剩余能量标注）的场景。
    /// 路径用 MainFile.ResPath 拼——合并进主模组时只改 ModId 一处。
    /// </summary>
    private static string EnergyCounterScenePath => $"{MainFile.ResPath}/scenes/energy_counter_thief.tscn";

    /// <summary>角色选择界面背景场景（全屏 TextureRect，`stretch_mode=6` = 等比**铺满**并裁掉多余）。</summary>
    private static string CharSelectBgScenePath => $"{MainFile.ResPath}/scenes/char_select_bg_thief.tscn";

    /// <summary>角色图标场景（地图 / 顶栏左上角头像等由场景构建，内部是 KeepAspectCentered 的 TextureRect）。</summary>
    private static string CharIconScenePath => $"{MainFile.ResPath}/scenes/char_icon_thief.tscn";

    /// <summary>商店（商人）形象场景：立于柜台后的盗贼立绘。</summary>
    private static string MerchantScenePath => $"{MainFile.ResPath}/scenes/merchant_thief.tscn";

    /// <summary>休息处（篝火）形象场景：席地而坐的盗贼。</summary>
    private static string RestSiteScenePath => $"{MainFile.ResPath}/scenes/rest_site_thief.tscn";

    /// <summary>
    /// 选人界面的背景。不覆写就回退到 <see cref="PlaceholderCharacterId"/> 的角色背景。
    /// 注意场景里那层 TextureRect 的 `stretch_mode = 6`（KeepAspectCovered）——
    /// 所以**背景图的像素尺寸不敏感**，只有比例与分辨率有意义（见 arts/thief背景.png，16:9）。
    /// </summary>
    public override string CustomCharacterSelectBg => CharSelectBgScenePath;

    /// <summary>
    /// 选人按钮上的角色立绘。本体槽位是**竖图、比例 132:195 ≈ 0.677**
    /// （两个已发布角色的文件比例分别是 0.6756 / 0.6776，与本注释三方吻合）。
    /// 实际像素随你——给高分辨率的同比例图更清晰（盗贼这份 1032×1524）。
    /// </summary>
    public override string CustomCharacterSelectIconPath => "char_select/thief/icon.png".ImagePath();

    /// <summary>角色图标场景（<c>Character.Icon</c>：地图/顶栏等）。</summary>
    public override string CustomIconPath => CharIconScenePath;

    /// <summary>
    /// 小图标（战斗顶栏 / 先古对话 / 运行历史 / 联机大厅等）。
    ///
    /// ⚠️ **必须与本体同规格（88×88）**：这些槽位是**按原生尺寸**贴图、不缩放的 ——
    /// 用大图（曾在吟游上用过 1254×1254）会在**结算/运行历史界面上铺满整屏**（玩家报过）。
    /// </summary>
    public override string CustomIconTexturePath => "char_select/thief/character_icon.png".ImagePath();

    /// <summary>
    /// 小图标的剪影层：游戏会在小头像**后面**叠一层纯白 alpha 形状（由引擎自行上色）。
    /// 不覆写就会沿用占位角色的剪影。同样必须 88×88。
    /// </summary>
    public override string CustomIconOutlineTexturePath => "char_select/thief/character_icon_outline.png".ImagePath();

    /// <summary>
    /// 战斗手牌区的大能量计数器：自定义贴图计数器场景（纯 Godot 节点，BaseLib 运行时转 NEnergyCounter，
    /// 数字 Label 由引擎绑定）。**不覆写就会回退到 <see cref="PlaceholderCharacterId"/> 指定的角色**——
    /// 也就是静默猎手的能量球。
    ///
    /// ⚠️ 场景里的几组数值（128 画布 / pivot 64,64 / Label offset_top 41 offset_bottom 85 /
    /// font_size 30）**一个都别动**：引擎把费用数字画在图标节点的**几何中心**，
    /// 改了就偏。图标本体的居中由 arts/make_energy_icon.py 保证。
    /// </summary>
    public override string CustomEnergyCounterPath => EnergyCounterScenePath;

    /// <summary>
    /// 商店商人形象：贴图版 NMerchantCharacter 场景（自己挂游戏脚本 + 单根 Sprite2D）。
    /// 不覆写则回退 <see cref="PlaceholderCharacterId"/> 指定角色（静默猎手）的商人形象。
    ///
    /// ⚠️ 场景里的 `position (0,-271)` / `scale 0.3956` 是按**人物包围盒**折算的：
    /// 吟游的商店立绘（1299 高）用 0.4234 渲染出 542px 的人物屏幕高，盗贼立绘（1402 高）
    /// 要同样高 → 542/1370 = 0.3956；position.y 让包围盒底部落在 y=0（与吟游/瘟疫同款观感）。
    /// **换图就得重算这两个数**，否则会在商店里忽大忽小或悬空。
    /// </summary>
    public override string CustomMerchantAnimPath => MerchantScenePath;

    /// <summary>
    /// 休息处角色：BaseLib 的 NRestSiteCharacterFactory 会把这个场景转成 NRestSiteCharacter。
    ///
    /// ⚠️ 与商店不同，这里**节点 scale 不生效**——引擎按 **PNG 像素尺寸**生成碰撞盒，
    /// 所以尺寸必须在**图上**解决（`images/character/thief/rest_site.png`）：已按「人物等高」
    /// 缩放到 992px（对齐吟游的休息立绘，两者人物等高时身体比例一致）。
    /// 要调大小时重出图、别改 tscn。
    /// </summary>
    public override string CustomRestSiteAnimPath => RestSiteScenePath;

    /// <summary>
    /// 自己把自定义场景登记进 BaseLib 的"场景转换表"（路径 → 目标引擎节点类型）。
    ///
    /// BaseLib 本会在 <c>ModelDb.Preload</c> 的 postfix 里替我们登记，但那个 postfix 只要
    /// Preload 抛异常就会被整个跳过（瘟疫医生实测：ArisaMod × IntoTheSpireverse 的组合会让它抛
    /// CanonicalModelException）——届时计数器会留成裸 <c>Godot.Control</c>，别的 mod 一硬转换就崩。
    /// 这里在初始化时自己登记一遍，早于任何场景实例化，且不依赖别人的 postfix。
    /// 同路径同类型重复登记无害（表以路径为键）。
    ///
    /// 由 <c>MainFile.Initialize()</c> 调用。
    /// </summary>
    public static void RegisterCustomSceneConversions()
    {
        EnergyCounterScenePath.RegisterSceneForConversion<NEnergyCounter>();
        MerchantScenePath.RegisterSceneForConversion<NMerchantCharacter>();
        RestSiteScenePath.RegisterSceneForConversion<NRestSiteCharacter>();
    }

    /// <summary>角色 id（即本地化 key 的类名部分，如 STS2MOD-THIEF.title）。</summary>
    public const string CharacterId = "Thief";

    // ───────────────────────── 配色 ─────────────────────────
    // 取自 arts/thief.png：深色斗篷 + 苍白的头发 + 橄榄绿的皮甲与肤色高光。

    /// <summary>
    /// **角色主题色 = 黑色**（2026-10-12 作者定：「盗贼的主题色标为黑色」；此前是苍白的发色 `#d8dcc8`）。
    ///
    /// 落在画面上的是**统计界面里角色名的字色**（本体只有 `_nameLabel` 读 `CharacterModel.NameColor`，
    /// 见反编译源 139340 行）。与另外两处"黑色"是同一套口径，改这里就是改主题：
    ///  · 色彩哲学家事件里该池的颜色词 = 「黑色」（events 表的 `.title`，代码不用动）；
    ///  · 多人地图画线 = <see cref="MapPenColor"/>。
    ///
    /// ⚠️ 卡背（<see cref="CardFrameColor"/>）**刻意不跟**：它走本体的 HSV shader，
    /// `v → 0` 会把卡框纹理/边框/纹章整片抹成纯黑剪影（详见那里的注释）。浅灰 `#7d7d7d` 是调出来的。
    /// </summary>
    public static readonly Color Color = Colors.Black;

    /// <summary>
    /// 卡背 / 牌库小卡图标 / 遗物池·药水池边框色：**灰黑（炭黑）**。
    ///
    /// **两个方向各自只动一个数**（V 与 S 在 shader 里互不干扰）：
    ///
    /// · **明暗** 只看 V（= shader 的 `v`）：
    ///   `#1a1a1e`(12%) "太黑了" → `#3a3a42`(26%) 仍"太黑" → `#696969`(41%) 又说"亮一点"
    ///   → **`#7d7d7d`(49%) 当前**；再亮一档 `#909090`(56%)、`#a4a4a4`(64%)。
    /// · **灰/色偏** 只看 S：`#5f5f69` 的 S=9.5%（B 比 R/G 高 10，偏冷蓝）→ 玩家要"更偏灰"
    ///   → **归零成纯中性灰**。想加回一点冷调就把 S 往上调，形如 `#63636b`(S≈8%)。
    ///
    /// 改法：算出目标色后**保持 V（= max 通道）不变**，只改 R/G/B 的差。
    /// 例：V 49% = 125 → 中性灰 `#7d7d7d`；同亮度带一点冷调 `#767680`。
    ///
    /// ⚠️ **别用纯色块预览来估亮度**：贴图本身的像素大多比纯白暗得多，而 shader 是
    /// `col.rgb *= v`（整体缩放），所以**实际观感比同色值的纯色块暗一截**。
    /// 之前按纯色块挑的 12%/26% 都偏黑，就是栽在这里——要估就往纯色块之上再提一档。
    ///
    /// ① **别调到 `#000000`**：卡背走游戏本体的 HSV shader，
    /// <code>col.rgb = mix(vec3(0,0,0), col.rgb, v);</code>
    /// `v` 是**向纯黑插值**（等价于整体乘 v）。`v = 0` 会把 col.rgb 直接置 0 ——
    /// 卡框的纹理、边框、纹章**全部被抹掉**，只剩一个纯黑剪影。
    /// 这也是 V 不能太低的根本原因：**明暗层次完全靠 V 撑着**。
    ///
    /// ② **S 低不要紧**：那条 shader 里 `sat_shift` 只缩放色度（YIQ 的 I/Q 两个轴），
    /// **不碰亮度 Y**，所以 S 再低也丢不了明暗对比（对比度来自贴图本身的 luminance）。
    /// "低饱和看起来像没上色"那个坑说的是**对比度**，不是饱和度——在这里 V 才是关键。
    /// 所以想更"灰"就往 0 调 S，想更"黑"就往下调 V（但别到 0）。
    /// </summary>
    public static readonly Color CardFrameColor = new("7d7d7d");

    /// <summary>
    /// 地图上拖路径时那道画笔的颜色 = **黑色**（2026-10-12 作者要求「多人模式下，盗贼的地图画线应该是黑色」）。
    ///
    /// 与主题色 <see cref="Color"/> 同口径。⚠️ **这等于本体默认值**（`CharacterModel.MapDrawingColor`
    /// 就是 `Colors.Black`）—— 当年正是因为"黑线在一片暗色地图上看不清"才覆写成苔绿 `#8fa050`；
    /// 现在主题优先改回黑。实机若觉得看不清，**这里就是唯一调节点**（把色值往上提一档即可）。
    /// </summary>
    public static readonly Color MapPenColor = Colors.Black;

    /// <inheritdoc cref="MapPenColor"/>
    public override Color MapDrawingColor => MapPenColor;

    /// <summary>
    /// 联机时画给队友看的**目标线**颜色（不是地图画笔色，别混）。本体每个角色都把它和画笔色成对指定、
    /// 取同族更亮一档；不覆写就沿用默认黑，联机时同样看不见。
    ///
    /// ⓘ 2026-10-12 画笔改黑之后**这条刻意留着亮苔绿** —— 作者只点名了"地图画线"，
    /// 目标线留着亮色更利于队友辨认。要一起黑就把它也改成 <see cref="Color"/>。
    /// </summary>
    public override Color RemoteTargetingLineColor => TargetingLineColor;

    /// <summary>联机目标线用的亮苔绿（比画笔色提亮一档）。</summary>
    public static readonly Color TargetingLineColor = new("b7c878");

    // ───────────────────────── 战斗视觉 ─────────────────────────

    /// <summary>战斗中角色立绘（静态图，透明底全身像）。序列帧缺失时的回退。
    /// 路径用 MainFile.ResPath 拼而不是写死 res://ThiefMod —— 合并进主模组时只改 ModId 一处。</summary>
    /// <summary>战斗立绘静态图（合并时改名为 thief_model.png：主树那份 model.png 是吟游的战斗立绘）。</summary>
    private static string StaticModelPath => $"{MainFile.ResPath}/images/skins/thief_model.png";

    /// <summary>
    /// 战斗中角色的目标站高（像素）。基准 = 原版战斗角色（静默猎手 Bounds 高 ≈ 244，脚下为原点）。
    /// 实际缩放按"贴图非透明区域的高度"换算，因此换画布/换立绘不需要改这里。
    /// </summary>
    private const float CharacterHeightPx = 250f;

    /// <summary>
    /// 自定义战斗模型。两条路线按素材自动择优：
    ///  ① 序列帧（非 Spine 路线）：存在 res://StS2Mod/animations/thief/&lt;状态&gt;/frame_*.png 时，
    ///     由 PNG 现场生成 NCreatureVisuals，再绑定 Animation/ThiefSequenceAnimator 逐帧换贴图；
    ///  ② 静态立绘：无序列帧素材时退回单张立绘 PNG。
    /// 两者都缺失时返回 null，自动回退 PlaceholderID（静默猎手）的模型，不会崩。
    /// </summary>
    public override NCreatureVisuals? CreateCustomVisuals()
    {
        //① 序列帧路线：素材存在才走（首帧贴图即 idle 首帧，作为尺寸测量与脚底锚点的基准）。
        var sequence = ThiefSequenceAnimator.TryCreate();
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
            MainFile.Logger.Warn($"[{MainFile.ModId}] 立绘缺失（{StaticModelPath}），回退占位模型 {PlaceholderCharacterId}");
            return null;
        }

        var visuals = NodeFactory<NCreatureVisuals>.CreateFromResource(tex);

        // 尺寸对齐原版角色：优先测量贴图"非透明区域"的实际像素高度再换算缩放，
        // 这样不同画布/取景（正方形、横画布都能正确换算）都得到一致的世界尺寸。
        // 测量失败时退回按画布高度的旧基准（约 300px）。Bounds 与标记点随后按本体尺寸重算
        // （见 ApplyScaleToFactoryNodes——血条宽度就是 Bounds.Size.X，不能用画布尺寸）。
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
            // 反推参考状态的脚底锚点，用于给构图/比例不同的状态（cast/die）做补偿。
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
        // 立即处理 + TreeEntered 兜底（幂等）。实测 TreeEntered 回调不一定会触发，
        // 因此不能只依赖它。
        // 人物本体的画布像素尺寸：量到非透明区域就用它，否则退回整张画布。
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

    /// <summary>幂等标记的键（防止同一节点被重复缩放；TreeEntered 可能多次触发）。</summary>
    private const string AppliedMeta = "ThiefModScaled";

    /// <summary>
    /// 把工厂按原始画布像素创建的几何换算到缩放后的空间（幂等）：
    ///  - 所有 Marker2D 子节点（CenterPos/IntentPos/TalkPos…）的 Position *= scale；
    ///  - **%Bounds 按"人物本体"重算**（不是把画布尺寸乘 scale，见下）。
    /// 首次调用时打印一次子节点清单，便于确认工厂实际创建了什么。
    /// </summary>
    /// <param name="bodySizePx">
    /// 人物本体在画布上的像素尺寸（= 贴图非透明区域；量不到时退回整张画布）。
    /// </param>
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
            // ⚠️ Bounds **不能**拿"整张画布 × scale"来算（2026-09-26 玩家报"战斗中血条异常长"的根因）。
            // 工厂建的是 `Bounds.Size = 画布尺寸 × 1.1`（NCreatureVisualsFactory.CreateBareFromResource），
            // 而**血条宽度就等于 Bounds.Size.X**：
            //   NHealthBar.UpdateLayoutForCreatureBounds: x = bounds.Size.X + (24 - 怪物?.HpBarSizeReduction ?? 0)
            // 玩家生物没有 Monster → 偏移取 0 → 血条宽度 = Bounds.Size.X。
            // 吟游那种 720×960 竖画布，画布尺寸和人物差不多，乘 scale 还凑合；
            // 盗贼是 1280×720 横画布、人物只占中间一段 → 直接缩放得到 523 宽
            // （原版参考 Bounds 是 240×280），血条长出两倍多。
            // 所以这里按**人物本体尺寸**重算，口径与工厂一致（同样 ×1.1 留边）。
            var bodyWorld = bodySizePx * 1.1f * scale;
            bounds.Size = bodyWorld;
            bounds.Position = new Vector2(-bodyWorld.X * 0.5f, -bodyWorld.Y);
            bounds.SetMeta(AppliedMeta, true);
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] %Bounds 重算为 {bodyWorld}（本体 {bodySizePx}px × 1.1 × scale {scale:F4}）" +
                $"——血条宽度即此值，原版参考 240");
        }
    }

    /// <summary>
    /// 把引擎期望的两个唯一名标记点**摆到原版比例的位置**（不存在则先建）。
    ///
    /// **调用时机必须在 <see cref="ApplyScaleToFactoryNodes"/> 之后**：那个方法会先给标记点
    /// 乘一遍 scale，这里再覆盖成绝对值；顺序反了就会被乘歪。
    /// </summary>
    private static void EnsureEngineMarkers(NCreatureVisuals visuals)
    {
        SetMarker(visuals, "CenterPos", new Vector2(0f, -0.60f * CharacterHeightPx));
        SetMarker(visuals, "IntentPos", new Vector2(0f, -1.24f * CharacterHeightPx));
    }

    /// <summary>先按唯一名找，再按普通子节点名找（未入树时唯一名可能尚未注册）。</summary>
    private static Node? FindDirect(NCreatureVisuals visuals, string name)
        => visuals.GetNodeOrNull(name) ?? visuals.GetNodeOrNull("%" + name);

    /// <summary>
    /// 把标记点摆到指定位置：**已存在就改位置**，不存在才新建。
    ///
    /// 背景：<c>NCreatureVisuals._Ready</c> 读 `%IntentPos` 与 `%CenterPos`——
    /// 前者用来摆敌人意图（`NCreature.UpdateIntentContainer`），后者是 `VfxSpawnPosition`
    /// ——获得 power / 格挡盾牌等 VFX 与伤害/治疗数字的落点。
    /// 原版玩家角色以站高 244 为基准：CenterPos = -146（≈0.60×站高）、IntentPos = -302（≈1.24×站高）；
    /// 这里按同一比例用 <see cref="CharacterHeightPx"/> 换算（250 → -150 / -310）。
    ///
    /// ⚠️ **必须是"无条件设置"，不能写成"缺失才补"**（2026-09-26 修的一个真 bug）：
    /// BaseLib 的 `NCreatureVisualsFactory.GenerateNode` 里**已经有** `%CenterPos` 与
    /// `IntentPos` 两个分支，标记点**根本不缺**，只是它们的位置是按**整张画布**推出来的
    /// （CenterPos = 画布高×1.1×scale×0.4 —— 盗贼算出来 -117.7，比原版低 32px）。
    /// 旧写法 `if (GetNodeOrNull(name) is not null) return;` 于是**从来没生效过**；
    /// 它上面那句注释"工厂只创建 Bounds + Visuals、标记点全缺"是**错的**，坑就出在这里。
    /// （吟游/瘟疫共用同一套写法，同样中招，只是没人注意到数字偏低。）
    ///
    /// 运行时代码创建的节点需设置 Owner + UniqueNameInOwner 才能被 % 查找命中。
    /// </summary>
    private static void SetMarker(NCreatureVisuals visuals, string uniqueName, Vector2 position)
    {
        // 先按唯一名找，再按普通子节点名找（未入树时唯一名可能尚未注册）。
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

    /// <summary>
    /// 死亡动画等待时长 = die 素材实际时长（29 帧 ÷ 24fps ≈ 1.21s）。
    /// 序列帧路线下由驱动器播放并在末帧停留；引擎若读取此值即等待播完再推进死亡流程，
    /// 无素材时为 0、行为与以前一致。
    /// 注：BaseLib 文档注明该属性只在"用 Godot 动画且动画名含 Dead/die"时才被调用，
    /// 本角色是纯贴图换帧，因此这里主要是给引擎留一个正确值，不依赖它。
    /// </summary>
    public override float DeathAnimTime => ThiefSequenceAnimator.ProbeStateDuration(ThiefSequenceAnimator.StateDie);

    // ───────────────────────── 角色属性 ─────────────────────────

    public override Color NameColor => Color;

    /// <summary>
    /// 语法性别（只影响本地化里的代词选择，不必然对应角色的性别认同——见枚举自身的文档）。
    /// 沿用瘟疫/吟游的取值；要改的话记得**同时改 characters.json 的
    /// pronounObject / possessiveAdjective / pronounPossessive / pronounSubject 四条**，
    /// 否则代词会和这里的取值打架。
    /// </summary>
    public override CharacterGender Gender => CharacterGender.Masculine;

    /// <summary>起始生命。参考吟游 70（本体静默猎手同为 70）。</summary>
    public override int StartingHp => 70;

    /// <summary>
    /// 盗贼的**基础预谋上限 = 4**（其他角色默认 2，见 <see cref="Premeditation.DefaultMax"/>）。
    ///
    /// 这只是"基础值"：真实上限还要加上遗物加成（<see cref="IPremeditationModifier"/>）
    /// 与本场战斗内的临时加成（`PremeditationSlotsPower`），最终由
    /// <see cref="Premeditation.Max"/> 汇总并夹到最低 2 —— 所以这个数**可以**比 2 小，
    /// 会被解析器兜住。
    /// </summary>
    public int BasePremeditation => 4;

    /// <summary>
    /// 起始卡组：4 打击 + 4 防御 + 1 谋划 + 1 随机应变
    /// （设计稿 cards_thief.md 的「初始卡：4打击 4防御／谋划／随机应变」）。
    /// </summary>
    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikeThief>(), ModelDb.Card<StrikeThief>(),
        ModelDb.Card<StrikeThief>(), ModelDb.Card<StrikeThief>(),
        ModelDb.Card<DefendThief>(), ModelDb.Card<DefendThief>(),
        ModelDb.Card<DefendThief>(), ModelDb.Card<DefendThief>(),
        //谋划：预谋的来源（1 费技能，获得 1(2) 点预谋 + 给目标 1 层弱点）。
        ModelDb.Card<Scheme>(),
        //随机应变：开战时三选一，把自己变成一张其他颜色的普通卡（详见 WingIt.cs）。
        ModelDb.Card<WingIt>()
    ];

    /// <summary>
    /// 起始遗物：**幸运币**（<see cref="LuckyCoin"/>，Starter 稀有度）。
    /// 战斗开始 +1 预谋；每打出一张非黑色牌（非盗贼职业池）再 +1。
    ///
    /// ⚠️ **这里不能返回空列表**——空列表会让角色在选人界面点不下去：
    /// <c>NCharacterSelectScreen</c> 更新角色信息面板时**无保护地取下标 0**
    /// （已反编译核实 0.107 的第 836 / 869 行、0.111 同构）：
    /// <code>
    /// if (!charSelectButton.IsLocked) {
    ///     ...
    ///     if (!_selectedButton.IsRandom) {
    ///         RelicModel relicModel = characterModel.StartingRelics[0];   // ← 没有 Count 保护
    ///         _relicTitle.Text = relicModel.Title.GetFormattedText();
    ///         ...
    /// </code>
    /// 所以空集合 → 点盗贼的瞬间 IndexOutOfRangeException，**"能选中角色"这条验收点直接过不去**。
    /// （<c>CharacterModel.StartingRelics</c> 本身是 abstract，不覆写连编译都过不去。）
    ///
    /// **Starter 不进任何奖励桶，只能在这里显式挂载**；<see cref="ThiefRelicPool"/> 只管
    /// Common/Uncommon/Rare 的战利品与商店货。
    ///
    /// 历史：骨架期这里借的是静默猎手的「环蛇之戒」（占位资源同一口径），2026-10-02 换成自备的幸运币。
    /// </summary>
    public override IReadOnlyList<RelicModel> StartingRelics => [ModelDb.Relic<LuckyCoin>()];

    /// <summary>
    /// 初始金币 **150**（2026-10-12 作者指定；本体**可玩**角色只有 5 个 —— Ironclad / Silent /
    /// Regent / Necrobinder / Defect，见 `ModelDb.AllCharacters` 的硬编码数组 —— 它们全是 99。
    /// 反编译源里另有 3 处 `=> 99` 属于 `DeprecatedCharacter` / `Deprived` 这类内部伪角色，不在名单里。）
    ///
    /// 基类链：`CharacterModel.StartingGold` 是 **abstract**，BaseLib 的
    /// `PlaceholderCharacterModel` 把它实现成 99 —— 我们原先一直是吃这个默认值。
    ///
    /// 给盗贼加量是**成体系**的改动，不只是开局多买一件：
    ///  · 「赃物」在战斗结束后转化成的就是金币 → 金币收益属于盗贼的正反馈；
    ///  · 「硬币射击」每拥有 150（120）金币伤害翻倍 —— 150 正好是第一档（升级后 120 即翻倍），
    ///    开局这件牌立刻吃满一层，不再是"攒到中期才像样"。
    /// </summary>
    public override int StartingGold => 150;

    // 三个专属池
    public override CardPoolModel CardPool => ModelDb.CardPool<ThiefCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<ThiefRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<ThiefPotionPool>();
}
