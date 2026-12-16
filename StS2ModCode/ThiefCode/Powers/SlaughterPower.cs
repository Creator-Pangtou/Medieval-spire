using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「虐杀」的载体：**对残血的敌人造成的伤害提升 50%**（罕见偏上的 1 费能力）。
///
/// 设计稿：`虐杀：1费能力：对生命值低于50%（75%）的敌人造成的伤害提升50%。`
/// —— 阈值随升级变（50 → 75），**加成固定 50%**。
///
/// ## 层数存的是"血量阈值"，不是"强度"
/// ⚠️ 这是本 power 唯一反直觉的地方：`PowerStackType.Single` 的层数**恒为 1**
/// （枚举注释原文 "Amount is hidden, and is always 1"），存不下 50/75 这种参数，
/// 所以这里用 `Counter`、**把血量阈值百分比放进 `Amount`**。好处是描述里
/// `{Amount}` 能直接印出「低于50%」，玩家看状态栏也读得懂；代价是**打出第二张必须自己处理** ——
/// 引擎对 Counter 的重复施加是"相加"（50+50=100 会变成"永远触发"），
/// 所以重复施加由本 power 的 <see cref="TryModifyPowerAmountReceived"/> 接管：
/// 最终层数固定为 `max(当前, 本次)`——升级版（75）覆盖基础版（50），基础版不能覆盖升级版，
/// 同值重复打出也不会变大。卡片侧只负责传绝对阈值。
///
/// ## 判定口径
///  · **只算拥有者（自己）造成的伤害**（`dealer == Owner`）—— 队友/敌人打残血怪不吃这个加成；
///  · **只算"低于"阈值**（严格小于，照设计稿的"低于"），血量正好等于 50% 时不触发；
///  · 判据抄本体「红面具」`RedSkull` 的写法：`CurrentHp < MaxHp × 阈值%`；
///  · **不限攻击**：设计稿写的是"造成的伤害"，所以中毒/灼烧这类非攻击来源同样吃加成
///    （这一点与本体易伤 `VulnerablePower` 的 `props.IsPoweredAttack()` 不同，是刻意的）。
///
/// 倍率是**独立通道**，与预谋/易伤相乘：`伤害 × 1.5 × (1+0.25×预谋) × 易伤`。
/// </summary>
public sealed class SlaughterPower : ThiefPower
{
    /// <summary>加成倍率：+50%（设计稿固定，不随升级/层数变化）。</summary>
    private const decimal Multiplier = 1.5m;

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 血量阈值百分比（50 / 75）—— 为什么不用 Single 见类注释。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 可覆盖、只升不降：已有 50 时打出升级版（75）→ 最终 75；已有 75 时打出基础版（50）→ 不变；
    /// 同值重复打出 → 不变。
    ///
    /// 只在**已有同名 power** 时被调用（新 power 还没进监听列表），返回的是"本次要增加的差值"：
    /// `max(当前, 本次) - 当前`。升级版覆盖基础版 = +25；反向 = 0。
    /// </summary>
    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (target != Owner) return false;
        if (canonicalPower.Id != Id) return false;

        modifiedAmount = Math.Max(Amount, amount) - Amount;
        return true;
    }

    // ⚠️ 两个游戏版本的钩子签名不同（0.111 多第 6 参 CardPlay?）——只在签名处分叉、共用逻辑体
    //    （与 PremeditationPower / 吟游 SforzandoPower 同一写法）。
#if BETA
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => MultiplierFor(target, dealer);
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => MultiplierFor(target, dealer);
#endif

    /// <summary>
    /// 倍率本体（两版本共用）：残血敌人 ×1.5，其余原样。
    /// 返回 1m（不是 0m）表示"不改变伤害"；预览路径（牌还在手里）也会调到它，
    /// 所以悬停残血敌人时卡面数字会跟着变大 —— 与易伤同一个机制。
    /// </summary>
    private decimal MultiplierFor(Creature? target, Creature? dealer)
    {
        if (Amount <= 0) return 1m;

        //只加成"自己造成的伤害"（多人下队友的伤害不吃）。
        if (Owner is null || dealer != Owner) return 1m;

        if (target is not { } victim || victim.MaxHp <= 0) return 1m;

        //"低于阈值" = 严格小于（判据照本体红面具 RedSkull 的 CurrentHp vs MaxHp × 百分比）。
        if ((decimal)victim.CurrentHp >= (decimal)victim.MaxHp * (Amount / 100m)) return 1m;

        return Multiplier;
    }
}
