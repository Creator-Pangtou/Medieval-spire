using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace StS2Mod.ScholarCode.Keywords;

/// <summary>
/// 学者的自定义卡牌关键词：**法术 / 枯竭 / 智慧 / 守藏**。（法力机制 2026-11-29 删除）
///
/// 本地化 key = 命名空间首段大写 + "-" + **字段名整体转大写**，即
/// `STS2MOD-SPELL.title` / `.description`（见 localization/{zhs,eng}/card_keywords.json）。
///
/// ⚠️ **关键词的 id 不插下划线** —— 与卡牌/能力模型的 id 规则**不一样**（那些走 Slugify）。
/// 字段 `Spell` 的 key 就是 `STS2MOD-SPELL`。
/// ⚠️ **字段名一旦发布不能改**：BaseLib 的自定义枚举值由「命名空间 hash + 字段名 hash」生成，
/// 改名等于换 id（老存档里的牌会认不出这个关键词）。
/// </summary>
public class ScholarKeywords
{
    /// <summary>
    /// 法术：**可以透支能量打出**——能量不足时按你现有能量付费，差额每点转化为 1 层
    /// <see cref="Depletion"/>。法术牌描述里**标金**的数值会被 <see cref="Wisdom"/> 影响。
    ///
    /// 承载：透支逻辑在 <see cref="Cards.ScholarCard.TryModifyEnergyCostInCombat"/> +
    /// <see cref="Cards.ScholarCard.ApplyOverdraftAsync"/>；枯竭时不可打出由
    /// <see cref="Cards.ScholarCard.IsPlayable"/> 拦。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Spell;

    /// <summary>
    /// 枯竭：**无法打出法术牌**，每回合（自己回合开始）衰减 1 层。
    /// 承载在 <see cref="Powers.DepletionPower"/> 上。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Depletion;

    /// <summary>
    /// 智慧：**影响法术的强度**。法术牌里标金的数值会按层数加成（例如「魔弹术」的段数 = 2 + 智慧）。
    /// 承载在 <see cref="Powers.WisdomPower"/> 上；本版本还没有产出智慧的卡，先留接口。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Wisdom;

    /// <summary>
    /// 守藏：**每当这张牌被保留时，触发额外效果**（参考一代「时之沙」）。
    ///
    /// ⚠️ **守藏 ≠ 自带保留**：守藏牌默认照常被弃置，只有当别的效果把它保留下来
    /// （书签的单回合保留、沉稳之类的全体保留、外来的保留词条）时才算触发。
    /// 判定用 `HoardEffects.WillBeRetainedThisFlush`（自身保留 **或** 整手不弃/RetainHandPower），触发点收在
    /// <see cref="Cards.ScholarCard.BeforeFlush"/>，具体效果由各卡覆写
    /// <see cref="Cards.ScholarCard.OnHoardRetainedAsync"/>。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Hoard;
}
