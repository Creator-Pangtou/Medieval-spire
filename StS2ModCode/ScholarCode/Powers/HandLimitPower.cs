using System;
using BaseLib.Hooks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 手牌上限加成（「满腹经纶」）：层数 = **手牌上限 +N**。
///
/// **生效链路（2026-11-24 修正）**：实现 BaseLib 的 <see cref="IMaxHandSizeModifier"/>。
/// 本体 `CardPile.MaxCardsInHand` 写死 10，BaseLib 会把引擎里所有读它的地方转换成
/// `BaseLib.Patches.Hooks.MaxHandSizePatch.GetMaxHandSize(player, base)`，再遍历所有
/// `IMaxHandSizeModifier`；RitsuLib 安装时也会把 `CardPileCmd.DrawInternal` 等目标
/// 转到 `MaxHandSizeCalculator.Calculate(player)`（同样走这个接口）。
/// **不能再靠给 `CardPile.MaxCardsInHand` 加 postfix**：RitsuLib 的重写会把 getter 调用整段换掉，
/// 补丁直接失效 → 手牌上限停在 10（2026-11-24 实机：满腹经纶后学无止境仍只抽到 10 张）。
///
/// **层数最多叠到 10**（= 手牌上限最多 +10，合计 20 封顶；用户 2026-11-23 口径）。
/// 钳制走 <see cref="TryModifyPowerAmountReceived"/>：本体施加/加层的两条路
/// （`PowerCmd.Apply` 新建实例、`PowerCmd.ModifyAmount` 叠层）都会经过这个钩子，
/// 所以任何来源给满腹经纶加层都超不过 10；到顶后再打满腹经纶，层数不变（照常抽牌）。
/// </summary>
public sealed class HandLimitPower : ScholarPower, IMaxHandSizeModifier
{
    /// <summary>最大叠加层数（= 手牌上限最大 +10）。</summary>
    public const int MaxStacks = 10;

    /// <summary>手牌上限的硬封顶（基础 10 + 加成最多到 20；用户 2026-11-23 口径）。</summary>
    public const int MaxTotalHandSize = 20;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>把自己的层数加到拥有者的手牌上限上（BaseLib / RitsuLib 的手牌上限计算器都会调它）。</summary>
    public int ModifyMaxHandSize(Player player, int currentMaxHandSize)
    {
        if (player != Owner.Player) return currentMaxHandSize;
        return currentMaxHandSize + (int)Amount;
    }

    /// <summary>封顶 20（只在该 power 存在且层数 &gt; 0 时收紧，和旧的 getter 补丁口径一致）。</summary>
    public int ModifyMaxHandSizeLate(Player player, int currentMaxHandSize)
    {
        if (player != Owner.Player || Amount <= 0m) return currentMaxHandSize;
        return Math.Min(MaxTotalHandSize, currentMaxHandSize);
    }

    /// <summary>
    /// 把「即将增加的层数」钳到 <see cref="MaxStacks"/> 以内。
    /// 只处理**正向加层**（负数是移除/衰减，放行）；只处理目标就是自己身上的满腹经纶。
    /// 到顶时返回 0 → 本体不会再触发层数变化/飘字，浮层数停在 10。
    /// </summary>
    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (canonicalPower is not HandLimitPower) return false;
        if (target != Owner) return false;
        if (amount <= 0m) return false;

        decimal room = MaxStacks - Amount;
        if (room <= 0m)
        {
            modifiedAmount = 0m;
            return true;
        }

        if (amount <= room) return false;

        modifiedAmount = room;
        return true;
    }
}
