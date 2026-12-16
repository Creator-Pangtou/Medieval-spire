using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 精进：已升级的攻击牌额外造成 <c>Amount</c> 点伤害；已升级的技能牌额外获得 <c>Amount</c> 点格挡。
///
/// **可叠加（2026-11-30 作者口径）**：`PowerStackType.Counter`，每次打出精进把本次的
/// 加成值（2 / 升 3）**加到层数上**——层数就是当前总加成，buff 图标直接显示层数；
/// 混打普通/升级版（2+3）也按实际数值累加。
///
/// 判定：cardSource 是自己拥有、已升级、类型为攻击/技能的战斗牌——
///   · 伤害：ModifyDamageAdditive，dealer 必须是主人（攻击牌本体、守藏伤害等都算，因为来源是那张牌），
///     且**必须是正攻击伤害**（Move 且非 Unpowered）——附魔「腐化」的自伤同样带着这张牌当
///     cardSource、dealer 也是主人，不过这道闸的话 2 点自伤会被加成翻倍（2026-12-13 报）；
///   · 格挡：ModifyBlockAdditive，**不限制受益者**——给予队友格挡的技能牌同样吃加成
///     （作者 2026-11-29 口径：卡面上的所有格挡数值都能吃到）；只要求是"卡牌/怪物行动"格挡，
///     不吃 Unpowered 面板值。
///
/// ⚠️ 类名/entry 必须与 Medieval Spire 的 `RefinementPower`（精益求精）区分开：
/// 两边 namespace 都是 `StS2Mod.*` → 都生成 `STS2MOD-<类名>`，撞名会让 ModelDb 启动即崩
/// （DuplicateModelException，2026-11-29 实机）。卡名本身不用改。
/// </summary>
public sealed class ScholarRefinementPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：层数 = 总加成值，图标直接显示层数（可叠加）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (Amount <= 0m) return 0m;
        //⚠️ 只加成"正经的攻击伤害"（Move 且非 Unpowered）：附魔「腐化」的自伤会把
        //   cardSource 记成这张牌、dealer 记成主人，只按来源认亲的话 2 点自伤会被
        //   +Amount 加成（基础精进 +2 → 正好"翻倍"）。与「鼓点」/「复节奏」/「全力以赴」
        //   同款闸（2026-10-17 那次的老坑）。
        if (!props.IsPoweredAttack()) return 0m;
        if (cardSource is null || cardSource.IsCanonical) return 0m;
        if (!cardSource.IsUpgraded || cardSource.Type != CardType.Attack) return 0m;
        if (cardSource.Owner != Owner.Player) return 0m;
        if (dealer != Owner) return 0m;

        return Amount;
    }

    public override decimal ModifyBlockAdditive(
        Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (Amount <= 0m) return 0m;
        if (cardSource is null || cardSource.IsCanonical) return 0m;
        if (!cardSource.IsUpgraded || cardSource.Type != CardType.Skill) return 0m;
        if (cardSource.Owner != Owner.Player) return 0m;
        //受益者不限（给队友的格挡也算）；只看来源是这张已升级的技能牌。
        if (!props.IsPoweredCardOrMonsterMoveBlock()) return 0m;

        return Amount;
    }
}
