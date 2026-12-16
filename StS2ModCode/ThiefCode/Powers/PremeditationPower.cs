using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Cards;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 预谋的**当前值**载体（层数 = 当前预谋值）。
///
/// 规则：
///  1. **每点预谋使拥有者的攻击伤害 ×(1 + 0.25×N)** —— 线性叠加，见 <see cref="MultiplierFor"/>。
///  2. **打出攻击牌后失去全部预谋**（`AfterCardPlayed` 整叠扣）。
///
/// 为什么当前值放 power 而不是自己记账：power 属于战斗状态，**多人自然同步**、
/// 每场战斗自动重建、且"整叠消耗"在本体（`VigorPower`）与工程（`CadencePower`）都有现成范式。
///
/// 为什么不显示图标（<see cref="IsVisibleInternal"/>）：头顶那条分段槽就是这个资源的展示，
/// 再挂一个 power 图标是重复的。先例：吟游的 `BardExtraTurnPower` 也是这么隐藏的。
/// </summary>
public sealed class PremeditationPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>不画 power 图标 —— 头顶的分段槽取代它（`PowerModel` 本体注释指定的覆写点）。</summary>
    protected override bool IsVisibleInternal => false;

    // ⚠️ 两个游戏版本的钩子签名不同（0.111 多第 6 参 CardPlay?）。判断逻辑完全一样，
    //    所以只在签名处分叉、共用下面那个逻辑体 —— 与吟游 SforzandoPower 同一写法。
#if BETA
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => MultiplierFor(cardSource, props);
#else
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => MultiplierFor(cardSource, props);
#endif

    /// <summary>
    /// 倍率本体（两版本共用）：
    ///
    ///     ×(1 + 0.25 × Amount)
    ///
    /// **线性叠加，严禁写成"逐点 ×1.25"**：
    ///   4 点正确 = 1 + 0.25×4 = **×2.0（+100%）**
    ///   4 点错误（复利）= 1.25⁴ = ×2.44 —— 打 6 伤牌会得到 15 而不是 12。
    ///
    /// 这是**独立倍率**（与易伤同类），不是加算池项：所以同时有力量/易伤时，
    /// 最终是 `(基础 + 力量) × 本倍率 × 易伤`，而不是把加成塞进加算池。
    ///
    /// 预览路径（牌还在手里）与结算路径都会调到这里，判据都不用 `cardPlay` —— 所以卡面数字
    /// 会与结算结果同口径，不会出现"卡面显示 A、打完是 B"。
    /// </summary>
    private decimal MultiplierFor(CardModel? cardSource, ValueProp props)
    {
        //没层数就原样放行。注意必须返回 1m（不是 0m），否则伤害会被抹成 0。
        if (Amount <= 0) return 1m;

        if (cardSource is null) return 1m;
        if (cardSource.Type != CardType.Attack) return 1m;

        //只加成"自己打出的"攻击 —— 队友（多人）与敌人的伤害都不吃。
        if (Owner is null || cardSource.Owner?.Creature != Owner) return 1m;

        //只认"攻击伤害"（不吃中毒/灼烧这类非攻击来源），判据照抄本体 VulnerablePower。
        if (!props.IsPoweredAttack()) return 1m;

        return 1m + Premeditation.DamagePerPoint * Amount;
    }

    // ⚠️ **格挡倍率没有版本签名差异** —— 反编译两个 refs 核实：0.107.1 与 0.111.0 的
    //    `ModifyBlockMultiplicative` 都是 `(Creature, decimal, ValueProp, CardModel?, CardPlay?)`。
    //    有差异的只有**伤害**钩子（0.111 才多第 6 参），别把两者混为一谈（我第一版就这么写错了，CS0115）。
    public override decimal ModifyBlockMultiplicative(Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
        => BlockMultiplierFor(target, props, cardSource);

    /// <summary>
    /// 格挡倍率（两版本共用）—— **只给「谨慎」那一张牌**，口径与攻击的预谋倍率完全一致：
    /// `×（1 + 0.25 × N）`，线性叠加、非复利（4 点 = ×2.0）。
    ///
    /// ⚠️ **为什么挂 power 而不是挂卡上**：倍率钩子对**每个监听者各乘一次**（牌堆里每张牌都在名单里），
    /// 挂卡上必须靠 `cardSource == this` 早退才安全；而"预谋的规则持有方"本来就是本 power ——
    /// 放这里与伤害倍率同处一地，两条口径不会走散。
    /// **判据必须收窄到具体那张牌**，否则玩家所有格挡牌都会吃这个倍率。
    ///
    /// 卡面为什么会跟着变：`BlockVar.UpdateCardPreview` 走的是同一条 `Hook.ModifyBlock`，
    /// 预览时 `cardPlay` 为 null 但 `cardSource` 就是那张牌 —— 所以判据不看 `cardPlay`。
    /// </summary>
    private decimal BlockMultiplierFor(Creature target, ValueProp props, CardModel? cardSource)
    {
        if (Amount <= 0) return 1m;

        //只有「谨慎」吃这个倍率（将来若做第二张，在这里放行即可）。
        if (cardSource is not Wary) return 1m;

        if (Owner is null || target != Owner) return 1m;
        if (cardSource.Owner?.Creature != Owner) return 1m;

        //只认"卡/怪打出的格挡"（判据照抄本体 UnmovablePower / FrailPower）。
        if (!props.IsCardOrMonsterMove()) return 1m;

        return 1m + Premeditation.DamagePerPoint * Amount;
    }

    /// <summary>
    /// 打出攻击牌后**整叠清空**。
    ///
    /// 用 `PowerCmd.ModifyAmount` 而不是直接改字段 —— 它走引擎管线（含前后置钩子），
    /// 这样扣层对其他监听者与卡面都是可见的。
    ///
    /// 不必像 `CadencePower` 那样"武装 + 快照 + 只在实际吃到加成才消耗"：
    /// 预谋的规则是**只要打出攻击牌就清空**（跟打没打中、是不是 0 伤害无关），
    /// 所以读当前层数整叠扣即可。
    /// </summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0) return;

        //「精心谋划」冻结期间：攻击牌也不清空（另一道闸在 Premeditation.GainAsync 里，
        //两处共用 PremeditationLockPower.IsActive 这一个判据）。
        if (PremeditationLockPower.IsActive(Owner)) return;

        if (cardPlay?.Card is not { } card) return;
        if (card.Owner?.Creature != Owner) return;

        //"要不要清"由牌自己回答：盗贼卡默认**攻击牌清、技能/能力牌不清**（暗箭/谨慎两张例外各自覆写）；
        //非盗贼的牌（随机应变/顺手牵羊变出来的）按"是不是攻击牌"判 —— 核心规则与牌来自哪个池无关。
        bool clears = card is ThiefCard thief ? thief.ClearsPremeditation : card.Type == CardType.Attack;
        if (!clears) return;

        await PowerCmd.ModifyAmount(choiceContext, this, -Amount, null, null);
    }
}
