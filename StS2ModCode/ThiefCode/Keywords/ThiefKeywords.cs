using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace StS2Mod.ThiefCode.Keywords;

/// <summary>
/// 盗贼的自定义卡牌关键词。目前只有 **预谋**。
///
/// 本地化 key = 命名空间首段大写 + "-" + **字段名整体转大写**，即
/// STS2MOD-PREMEDITATION.title / .description（见 localization/{zhs,eng}/card_keywords.json）。
///
/// ⚠️ **关键词的 id 不插下划线** —— 与卡牌/能力模型的 id 规则**不一样**（那些走 Slugify，
/// `ShadowStrike` → `SHADOW_STRIKE`）。关键词这边是 `字段名.ToUpperInvariant()`：
/// 字段 `OtherColor` 的 key 是 **`STS2MOD-OTHERCOLOR`**（不是 `OTHER_COLOR`）。
/// **这条是分析器 STS001 亲口报出来的**（我按模型的习惯写成 `OTHER_COLOR`，直接编译失败）。
/// 由此也得出房子的规矩：**关键词字段尽量用单个单词**，别让两个字段只靠大小写区分
/// （`OtherColor` 与 `Othercolor` 会撞成同一个 key）。
///
/// ## 为什么只有这一个，以及为什么它必须是 keyword
///
/// **预谋是「全局规则型」**，不是吟游那种"贴牌条件标签"：
///   · 升调/降调是"这张牌在什么条件下成立"，所以**每张带它的牌各自挂 tag**；
///   · 预谋影响**所有**攻击牌（任何攻击都吃加成、都会清空它），所以**不可能也不该给每张攻击牌挂 tag**；
///   · 正确用法：**只有显式提到它的卡才挂 tag**（目前是「谋划」），完整规则写在 `.description` 里供 hover 查看，
///     头顶那条分段槽才是主要反馈。
///   · 它**必须**是 CardKeyword，因为预谋的 power 是隐藏的（`IsVisibleInternal => false`）——
///     卡面 hover 是玩家唯一能读到规则的地方。
///
/// **弱点不做成 keyword**：机制上它就是个 debuff power（地位等同于本体易伤/虚弱/污染，
/// 那三个也都不是 CardKeyword）。卡面上「弱点」两字的 hover 由 `Scheme.ExtraHoverTips` 里的
/// `HoverTipFactory.FromPower<WeakpointPower>()` 提供，敌人身上那个图标的说明来自 powers 表。
///
/// 因此**不需要** `CardBareKeywordPatch` 那种"裸关键词自动补一行"的补丁 ——
/// 那是给"整张牌都带这个行为"的关键词（乐曲/回声）用的；这里逐卡手写文案即可。
/// </summary>
public class ThiefKeywords
{
    /// <summary>
    /// 预谋：基础拥有 4 点预谋值上限（其他角色 2 点）。
    /// 每点预谋值使攻击伤害提高 25%（**线性叠加**，4 点 = +100%）。打出攻击牌后失去所有预谋值。
    ///
    /// ⚠️ 字段名一旦发布就不能改：BaseLib 的自定义枚举值由「命名空间 hash + 字段名 hash」生成，
    /// 改名等于换 id。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Premeditation;

    /// <summary>
    /// 隐匿：**层数回合内免疫攻击伤害，且你造成的攻击伤害翻倍**；
    /// **造成攻击伤害或失去生命值时，失去所有隐匿**（2026-10-06 设计稿定稿，2026-10-08 作者追加了"翻倍"那一条）。
    ///
    /// 与「预谋」同属**全局规则型**关键词（不是"贴牌条件标签"）：它改的是玩家自己的规则，
    /// 所以只有**显式授予它的牌**才挂 tag（目前是「阴影」，与「谋划」挂预谋同理），
    /// 完整规则写在 `.description` 里供 hover 查看。
    ///
    /// 承载在 <see cref="Powers.StealthPower"/> 上（单实例、可见、按层数叠 = 剩余回合数）。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Stealth;

    /// <summary>
    /// 技巧：**增加非黑色牌造成的伤害以及获得的格挡**（加算，数值等同于层数）。
    ///
    /// 它和「预谋」是**两种不同的加成**，别混：预谋挂在**盗贼自己的攻击**上（乘法 ×(1+0.25N)），
    /// 技巧挂在**非黑色牌**上（加算 +N，且伤害与格挡都吃）。
    /// 两者刻意错开作用面 —— 盗贼攒预谋强化自己的牌，而「技巧」反过来强化外来牌，
    /// 正好配合随机应变/顺手牵羊/一掷千金那套"用别人的牌打架"的思路。
    ///
    /// 承载在 <see cref="Powers.FinessePower"/> 上（单实例、可见、按层数叠）。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Finesse;

    /// <summary>
    /// 其他颜色：**非本职业卡池**的卡牌，**不包括无色牌**（2026-10-30 作者定稿口径）。
    ///
    /// 对盗贼（本关键词的归属职业）来说就是"非盗贼池"；其他职业拿到带「其他颜色」的盗贼牌时，
    /// 以**使用者自己的**职业池为基准排除 —— 与「复用」「随机应变」等实现一致
    /// （都取 `CharacterCardPools` 去掉 `Owner.Character.CardPool`）。
    ///
    /// 这是条**术语条目**（不挂在任何牌上、不带机制），存在的意义是让玩家在游戏里能查到
    /// "其他颜色"到底指什么。对应的"包含无色"口径见 <see cref="NotBlack"/>。
    /// </summary>
    [CustomEnum]
    public static CardKeyword OtherColor;

    /// <summary>
    /// 非黑色：**非盗贼卡池**的卡牌（**包含无色牌**）。
    ///
    /// 同样是术语条目。与 <see cref="OtherColor"/> 的差别只有一个：无色牌算不算。
    /// 卡面文案上的用法是「非[gold]黑色[/gold]」，用来描述"盗贼职业色之外的一切"。
    /// </summary>
    [CustomEnum]
    public static CardKeyword NotBlack;

    /// <summary>
    /// 工具：盗贼常用的工具，**属于无色牌**（设计稿）。挂在全部 6 张工具 token 上
    /// （<see cref="Cards.ThiefTool"/> 的基类声明，新工具自动带上）。
    ///
    /// 除了给玩家读的分类标签，它还是一条**机制判据**：「一应俱全」的"将每种工具放入手牌"
    /// 就是枚举所有带本关键词的卡（见 <c>FullKit.OnPlay</c>），所以加新工具不必改那张牌。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Tool;
}
