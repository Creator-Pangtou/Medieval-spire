using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 隐匿（Stealth）的载体 —— 设计稿（2026-10-08 定稿）：
/// **层数回合内免疫攻击伤害；你造成的攻击伤害翻倍；造成攻击伤害或失去生命值时，失去所有隐匿。**
///
/// ## 三件事分别落在哪条钩子上
///  1. **免疫攻击伤害** —— 两条一起写，照本体 `IntangiblePower`（它也是"上限 1"同一个套路）：
///     · `ModifyHpLostAfterOsty` 是**真正管扣血**的那条（Intangible 的注释原话：
///       "the HP loss logic is already handled by ModifyHpLostAfterOsty"）；
///     · `ModifyDamageCap` 管**格挡消耗与卡面预览**（不给这条，卡面会照旧显示原伤害、格挡照吃）。
///     ⚠️ 归零要用 `0m` 而不是 `decimal.Zero` 之外的哨兵：`ModifyDamageCap` 的**中性值是
///     `decimal.MaxValue`**（不是 0！），不适用时必须原样返回它，否则会把别人的伤害也压成 0。
///  2. **攻击伤害翻倍** —— `ModifyDamageMultiplicative` 返回 `2m`（与预谋的 `×(1+0.25N)` 各自独立相乘）。
///     必须挂在**单实例 power** 上：倍率钩子对每个监听者各乘一次，挂在卡模型上会变成"牌堆里 N 张同名牌 = 2^N"
///     （本工程的老坑，见吟游 SforzandoPower 的注释）。
///  3. **破隐**（造成攻击伤害 / 失去生命值）—— 见下面两条钩子 + `AfterCardPlayed`。
///
/// ## ⚠️ 破隐为什么要"延迟到这张牌结算完"（`_breakPending`）
/// "造成攻击伤害"字面上一发生就该破，但**多段攻击卡**（如暗影打击）会连发好几次伤害事件：
/// 若第一段就破，后面几段就吃不到翻倍了 —— 而**卡面预览算的是"整张牌都翻倍"**
/// （预览走同一条 `ModifyDamageMultiplicative`，那时 power 还在），于是卡面会骗人。
/// 本工程把"卡面显示 = 实际结算"当硬规矩（见 [[sts2mod-card-value-display]]），所以：
///  · **卡牌来源**的伤害：打个 `breakPending` 标记，等这张牌打完（`AfterCardPlayed`）再一起破 → 整张牌翻倍，卡面相符；
///  · **非卡牌来源**（能力/遗物/药剂直接造成伤害，`cardSource == null`）：立刻破。
/// 这是**判断**而非设计稿明文，若要改回"第一段就破"，删掉 `breakPending` 与 `AfterCardPlayed` 即可。
///
/// ⚠️ **为什么不用引擎自带的 `AfterAttack`**（它的注释正是"多段攻击在所有段打完后只跑一次，
/// 而 `AfterDamageGiven` 每段都跑"）—— 因为它只认 `AttackCommand`，而**大量伤害不走那条路**：
/// 本体的 `CreatureCmd.Damage` 有 94 处调用点（本模组的黑夜使者就是一例），那些伤害不会触发
/// `AfterAttack`，挂上去会漏破隐。所以延迟点只能选"牌/回合"这一级，而不是"攻击指令"这一级。
///
/// ## 回合计数：照本体 `IntangiblePower` 在**敌方回合结束时**减层
/// 用 `side == CombatSide.Enemy` → `PowerCmd.Decrement`（不是 `participants.Contains(Owner)`）。
/// 这是本体给"按回合计的防护型 buff"定的节奏（无形就是它），含义是：
/// **打出当回合起、每过一个完整回合减 1 层** —— 所以"2 层 = 你回合免疫 + 敌方回合也免疫"，
/// 正好覆盖隐匿最有用的那半（敌方回合的免疫）。
///
/// ## 已知边界
///  · 破隐**不看有没有被格挡**（不像 PlagiarizePower 要求 `UnblockedDamage > 0`）：
///    设计稿写的是"造成攻击伤害"而不是"造成伤害"，打出去就算 —— 代价是被完全格挡时也会白破一次；
///  · 免疫只认**攻击伤害**（`props.IsPoweredAttack()`）：中毒/灼烧这类非攻击来源照常扣血，
///    而它们一旦扣到血也会立刻破隐（"失去生命值"那条）。
/// </summary>
public sealed class StealthPower : ThiefPower
{
    /// <summary>攻击伤害的倍率（设计稿的"翻倍"）。</summary>
    private const decimal DamageMultiplier = 2m;

    /// <summary>随实例走的内部状态（同 LingeringEchoPower：InitInternalData + GetInternalData）。</summary>
    private class Data
    {
        /// <summary>本张牌已经打出了攻击伤害 → 等它结算完再破隐（见类注释）。</summary>
        public bool breakPending;
    }

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 还能维持几个回合（满月式的"回合数 buff"）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    // ⚠️ **不要再挂「隐匿」关键词的 hover**（2026-10-08 用户实机截图：鼠标移上去弹了两个框，
    //    下面那个是关键词词条，内容与本 power 自己的描述几乎逐字重复）。
    //    别的 power 挂关键词 hover 是因为**它自己那条描述解释不了规则**（比如「预谋」的 power 是隐藏的、
    //    只在卡面 hover 里才读得到完整规则）；隐匿不一样——本 power 自己的 description 就是那条规则，
    //    所以这里刻意**不覆写 ExtraHoverTips**（卡面那边仍然靠 `CanonicalKeywords` 自动挂，不受影响）。

    protected override object InitInternalData() => new Data();

    // ⚠️ `ModifyDamageCap` 在 0.111 也多了第 5 参 `CardPlay?`（0.107 是 4 参）——
    //    与 `ModifyDamageMultiplicative` 的版本差异**不是同一处**，两条都要各自分叉。
#if BETA
    public override decimal ModifyDamageCap(Creature? target, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => IsImmuneTarget(target, props) ? 0m : decimal.MaxValue;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => Doubles(dealer, props) ? DamageMultiplier : 1m;
#else
    public override decimal ModifyDamageCap(Creature? target, ValueProp props, Creature? dealer, CardModel? cardSource)
        => IsImmuneTarget(target, props) ? 0m : decimal.MaxValue;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => Doubles(dealer, props) ? DamageMultiplier : 1m;
#endif

    /// <summary>真正管扣血的那条（`ModifyDamageCap` 只管格挡与预览，见类注释）。两版本签名相同，不分叉。</summary>
    public override decimal ModifyHpLostAfterOsty(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => ApplyHpLossImmunity(target, props, amount);

    /// <summary>
    /// 「攻击伤害免疫」的唯一计算点。0.111–0.114 走上面的覆写；0.115+ 钩子签名变化导致覆写失配，
    /// 由 <see cref="StS2Mod.StS2ModCode.Patches.HpLossAfterOstyCompatPatch"/> 调同一方法。
    /// </summary>
    internal decimal ApplyHpLossImmunity(Creature? target, ValueProp props, decimal amount)
        => IsImmuneTarget(target, props) ? 0m : amount;

    /// <summary>"这一下是不是打在我身上的攻击伤害"（免疫的唯一判据）。</summary>
    private bool IsImmuneTarget(Creature? target, ValueProp props)
        => target == Owner && props.IsPoweredAttack();

    /// <summary>"这一下是不是我打出去的攻击伤害"（翻倍与破隐共用的判据）。</summary>
    private bool Doubles(Creature? dealer, ValueProp props)
        => dealer == Owner && props.IsPoweredAttack();

    /// <summary>由我造成的攻击伤害 → 破隐（卡牌来源延迟到该牌结算完，见类注释）。</summary>
    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (!Doubles(dealer, props)) return;

        //卡牌来源：记一笔，等 AfterCardPlayed 再破（多段攻击要整张牌都吃到翻倍）。
        if (cardSource is not null)
        {
            GetInternalData<Data>().breakPending = true;
            return;
        }

        await BreakAsync();
    }

    /// <summary>那张牌打完了 → 兑现延迟的破隐。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Data data = GetInternalData<Data>();
        if (!data.breakPending) return;

        data.breakPending = false;
        await BreakAsync();
    }

    /// <summary>失去生命值 → 破隐（`delta &lt; 0` 就是掉血；回血是 `&gt; 0`，不管）。</summary>
    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Owner) return;
        if (delta >= 0m) return;

        await BreakAsync();
    }

    /// <summary>敌方回合结束时减 1 层（照 IntangiblePower，见类注释）。</summary>
    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy) return;

        await PowerCmd.Decrement(this);
    }

    /// <summary>失去所有隐匿（整叠移除）。</summary>
    private async Task BreakAsync()
    {
        await PowerCmd.Remove(this);
    }
}
