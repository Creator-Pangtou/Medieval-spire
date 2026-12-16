using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace StS2Mod.PaladinCode.Keywords;

/// <summary>
/// 圣骑士的自定义卡牌关键词：**荣耀（Glory）** 与 **韧性（Tenacity）**。
///
/// 本地化 key = 命名空间首段大写 + "-" + **字段名整体转大写**，即
/// STS2MOD-GLORY.title / .description（见 localization/{zhs,eng}/card_keywords.json）。
///
/// ⚠️ **关键词的 id 不插下划线** —— 与卡牌/能力模型的 id 规则**不一样**（那些走 Slugify，
/// `GloryPower` → `GLORY_POWER`）。关键词这边是 `字段名.ToUpperInvariant()`：
/// 字段 `Glory` 的 key 就是 `STS2MOD-GLORY`（不是 `GLORY` / `GLORY_KEYWORD`）。
/// 由此也得出房子的规矩：**关键词字段尽量用单个单词**，别让两个字段只靠大小写区分。
///
/// ## 为什么荣耀必须是 keyword
///
/// 它是**全局规则型**关键词：改的是玩家自己的资源规则（格挡→攒层、掉血→掉层），
/// 而不是"某张牌在什么条件下成立"的贴牌标签：
///   · 它影响**所有**格挡（任何来源的格挡挡住伤害都会触发），不可能给每张防御牌挂 tag；
///   · 正确用法：**只有显式提到它的卡才挂 tag**（目前是「奉还」），完整规则写在
///     `.description` 里供 hover 查看，层数反馈走可见的 <see cref="Powers.GloryPower"/> 图标。
///   · 它必须可被玩家查询，因为荣耀的获取/失去是"被动发生"的，玩家需要一处规则说明。
/// </summary>
public class PaladinKeywords
{
    /// <summary>
    /// 荣耀：**层数范围 -25 ～ 25**。荣耀为正时，从卡牌中获得的格挡提升；荣耀为负时，
    /// 造成的攻击伤害提升。每点荣耀使对应效果提升 1%（25 = +25%，-25 = +25%）。
    ///
    /// "格挡伤害时获得荣耀 / 失去生命时失去荣耀"是**初始遗物「十字吊坠」**的被动，
    /// 不是关键词本身的规则（2026-11-02 重构）。承载在 <see cref="Powers.GloryPower"/> 上；
    /// 上下限可被「至高无上」翻倍（存在 <see cref="Utils.GloryHelper"/> 的战斗内数据里，不挂 power）。
    ///
    /// ⚠️ 字段名一旦发布就不能改：BaseLib 的自定义枚举值由「命名空间 hash + 字段名 hash」生成，
    /// 改名等于换 id（老存档里的牌会认不出这个关键词）。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Glory;

    /// <summary>
    /// 韧性：**失去生命值时，少失去层数点**（参考本体遗物「钨合金棍」）。
    ///
    /// 是**术语 + 规则**类关键词：卡面写了"获得/本回合获得韧性"的牌挂它，
    /// 完整规则在 `.description` 里供 hover 查看；实际减伤由
    /// <see cref="Powers.TenacityPower"/> 的 <c>ModifyHpLostAfterOsty</c> 承担。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Tenacity;

    /// <summary>
    /// 光环：**打出后进入光环牌堆，持续 2 回合，在回合开始时触发效果**；
    /// 打出光环牌堆中已有的光环会将其替换。
    /// （打出那一下按正常出牌结算、可选目标；持续回合内的触发为随机目标。）
    /// 效果结束后才按关键词进入弃牌堆/消耗堆。
    /// 触发不算出牌，伤害/格挡使用打出时快照的力量/敏捷。
    ///
    /// 字段名与本地化键绑定：`STS2MOD-AURA.title/.description`。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Aura;
}
