using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 荣耀（Glory）的**当前值载体**（层数 = 当前荣耀值）。
///
/// 2026-11-07 设计稿重构后的规则：
///   · **默认范围 -3 ～ 3**（上限可被「至高无上」「神圣之躯」提高、下限可被「至高无上」「堕落之魂」降低；上下限分别存储，不再互为相反数）。
///   · **荣耀为正**：每层使从卡牌中获得的格挡 +10%（3 层 = +30%）。
///   · **荣耀为负**：每层使造成的攻击伤害 +10%（-3 层 = +30%）。
///
/// 注意：**"格挡伤害时获得荣耀 / 失去生命时失去荣耀"不在这里**——那是初始遗物
/// 「十字吊坠」的职责。荣耀本身只是一条可被卡牌/遗物改写的资源，这样别的角色/事件
/// 拿到荣耀牌时不会凭空获得"挡伤攒荣耀"的被动。
///
/// 正负两侧都只作用于**拥有者自己**：
///   · 格挡：只加成 `cardSource` 属于自己且目标为自己的卡牌格挡（遗物/药水格挡不吃）；
///   · 伤害：只加成 `dealer` 为自己、且是攻击伤害（`IsPoweredAttack`）的伤害。
///
/// hover 文案按正负切换（<see cref="Description"/> 覆写）：正数显示格挡加成，
/// 负数显示攻击伤害加成，0 显示双向规则。
/// </summary>
public sealed class GloryPower : PaladinPower
{
    /// <summary>未经卡牌改写时的默认上下限（上限 3、下限 -3）。</summary>
    public const int DefaultCap = 3;

    public override PowerType Type => PowerType.Buff;

    /// <summary>
    /// 允许负层数——荣耀的合法范围是 [-下限, +上限]，负数不是"层数归零"。
    ///
    /// ⚠️ 不覆写这个开关时，本体的 <c>PowerModel.ShouldRemoveDueToAmount()</c> 会在
    /// 层数 ≤ 0 时把整个 power 移除：5 层荣耀受到 9 点伤害，`Apply(-9)` 算出 -4 后
    /// 立刻被当成"该移除了"，UI 里就只剩 0（实际是 power 没了）。
    /// </summary>
    public override bool AllowNegative => true;

    /// <summary>Counter：可见，玩家身上显示当前荣耀层数（可为负）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 悬停描述按当前正负切换：正数显示格挡加成、负数显示攻击伤害加成、0 显示双向规则。
    ///
    /// 走 smartDescription 通道而不是 Description：hover 分支会调用 `DynamicVars.AddTo(locString)`，
    /// 所以只要把绝对值放进一个 DynamicVar（<c>Bonus</c>），`{Bonus}` 就能正确解析；
    /// `{Amount}` 由 hover 自己补（带符号）。分析器要求存在 `STS2MOD-GLORY_POWER.smartDescription`，
    /// 我们用 `SmartDescriptionLocKey` 覆写实际读取的键（三个分支键另存）。
    /// </summary>
    protected override string SmartDescriptionLocKey
        => Amount > 0
            ? "STS2MOD-GLORY_POWER.descriptionBlock"
            : Amount < 0
                ? "STS2MOD-GLORY_POWER.descriptionDamage"
                : "STS2MOD-GLORY_POWER.descriptionZero";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Bonus", 0m),
        new DynamicVar("Cap", DefaultCap),
        new DynamicVar("Floor", DefaultCap)
    ];

    /// <summary>首次施加后把绝对值写进 Bonus，并同步当前上下限。</summary>
    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshBonus();
        RefreshRange();
        return Task.CompletedTask;
    }

    /// <summary>层数变化后同步 Bonus（含正负翻转）与上下限。</summary>
    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this)
        {
            RefreshBonus();
            RefreshRange();
        }

        return Task.CompletedTask;
    }

    private void RefreshBonus() => DynamicVars["Bonus"].BaseValue = Math.Abs(Amount) * 10m;

    /// <summary>
    /// 把当前荣耀上下限写进 DynamicVar（<c>{Cap}</c>/<c>{Floor}</c>），供状态栏 hover 实时显示范围。
    /// 上下限由 <see cref="Utils.GloryHelper"/> 的战斗内数据承载，变化时也会主动调这里刷新。
    /// </summary>
    internal void RefreshRange()
    {
        if (!IsMutable || Owner is not { } owner) return;
        if (!DynamicVars.ContainsKey("Cap")) return;

        DynamicVars["Cap"].BaseValue = Utils.GloryHelper.Cap(owner);
        DynamicVars["Floor"].BaseValue = Utils.GloryHelper.Floor(owner);
    }

    /// <summary>
    /// 正向：卡牌获得的格挡每层 +10% → ×(1 + Amount/10)。目标/来源都必须是拥有者自己。
    /// 格挡钩子两个版本签名一致（只有伤害钩子有版本差异）。
    /// </summary>
    public override decimal ModifyBlockMultiplicative(
        Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
        => BlockMultiplier(target, cardSource);

    private decimal BlockMultiplier(Creature target, CardModel? cardSource)
    {
        if (Amount <= 0) return 1m;
        if (target != Owner) return 1m;

        // 「破阵」自己把荣耀加成翻倍（每层 +20%），这里跳过常规倍率避免叠成平方。
        if (cardSource is PaladinBreakthrough) return 1m;

        // 普通卡牌格挡看 cardSource；光环触发不是出牌，没有 CardPlay/cardSource，
        // 用 AuraBlockDepth 把它认成"自己卡牌给的格挡"（强固光环的实时结算）。
        bool fromOwnerCard = cardSource?.Owner?.Creature == Owner
                             || (cardSource == null && PaladinAuraCard.AuraBlockDepth > 0);
        if (!fromOwnerCard) return 1m;

        return 1m + Amount / 10m;
    }

    // ⚠️ 0.111 的伤害钩子多第 6 参 CardPlay?；判断逻辑完全一样，只在签名处分叉。
#if BETA
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => DamageMultiplier(dealer, cardSource, props);
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => DamageMultiplier(dealer, cardSource, props);
#endif

    /// <summary>
    /// 负向：自己造成的攻击伤害每层 +10% → ×(1 + |Amount|/10)。
    /// 预览路径有时 dealer 为空、但 cardSource 是自己的牌，所以两者都认。
    /// </summary>
    private decimal DamageMultiplier(Creature? dealer, CardModel? cardSource, ValueProp props)
    {
        if (Amount >= 0) return 1m;

        // 「破阵」自己把荣耀加成翻倍（每层 +20%），这里跳过常规倍率避免叠成平方。
        if (cardSource is PaladinBreakthrough) return 1m;

        bool fromOwner = dealer == Owner
                         || (dealer == null && cardSource?.Owner?.Creature == Owner);
        if (!fromOwner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        return 1m + -Amount / 10m;
    }

    /// <summary>
    /// 把"已存在荣耀实例"的增减钳在上下限内（例如别的模组直接 Apply/ModifyAmount）。
    /// **第一次施加**时本实例还不是战斗监听者，这条钩子不会跑到自己身上——
    /// 所以所有正常入口都走 <see cref="GloryHelper.AddAsync"/>（它在源头先钳一次）。
    /// </summary>
    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (Owner is not { } owner || target != owner) return false;
        if (canonicalPower.Id != Id) return false;

        // 只做上下限钳制（外部直接 Apply 也兜住）。
        decimal clamped = Math.Clamp(Amount + amount, -GloryHelper.Floor(owner), GloryHelper.Cap(owner)) - Amount;
        if (clamped == amount) return false;

        modifiedAmount = clamped;
        return true;
    }
}
