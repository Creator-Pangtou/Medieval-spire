using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 弱点（Weakpoint）：**受到的攻击伤害提高，数值等同于层数**，且**不在回合结束衰减**
/// （这正是它区别于本体「易伤」的地方——易伤是固定 ×1.5、每回合减一层）。
///
/// 英文名刻意用 **Weakpoint** 而不是 Weakness：后者与本体已有的「虚弱 Weak」太近，
/// 玩家和后来的维护者都容易混。中文名「弱点」不受影响。
///
/// ⚠️ 用 <c>ModifyDamageAdditive</c>（**加算**）而不是 <c>ModifyDamageMultiplicative</c>：
/// 本体 <c>VulnerablePower</c> 是 <c>DynamicVar("DamageIncrease", 1.5m)</c> 的乘法，
/// 而本效果是"提高，等同于层数"——4 层就是 +4 点，不是 ×4。
/// 结构上照本体 `TaintedPower`（同样是 ModifyDamageAdditive = Amount、同样只作用于攻击），
/// **唯一区别是不写 `AfterSideTurnEnd` 里那段移除** —— 于是它不衰减。
///
/// 加算钩子挂在**单实例 power** 上，不存在"牌堆里 N 张同名牌 = 2^N"的乘算陷阱
/// （那个陷阱只属于挂在卡牌模型上的**乘法**钩子）。
/// </summary>
public sealed class WeakpointPower : ThiefPower
{
    public override PowerType Type => PowerType.Debuff;

    /// <summary>Counter：可见，敌人身上显示层数。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    // ⚠️ 两个游戏版本的钩子签名不同（0.111 多第 6 参 CardPlay?）。判断逻辑一样，只在签名处分叉。
#if BETA
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => BonusFor(target, props);
#else
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => BonusFor(target, props);
#endif

    /// <summary>
    /// 只有"打在这个 power 的持有者身上"的攻击伤害才加成。
    ///
    /// `props.IsPoweredAttack()` 这个判据照抄本体 <c>VulnerablePower</c> ——
    /// 它保证只对**攻击伤害**生效，不吃中毒/灼烧这类非攻击来源。
    /// </summary>
    private decimal BonusFor(Creature? target, ValueProp props)
        => (target == Owner && props.IsPoweredAttack()) ? Amount : 0m;
}
