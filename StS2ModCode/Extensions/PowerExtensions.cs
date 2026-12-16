using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.StS2ModCode.Extensions;

/// <summary>
/// 减益（debuff）判定与层数口径的统一出口。
///
/// 关键在于**负数力量/敏捷**：StrengthPower / DexterityPower 是 AllowNegative 的 power，
/// 层数为负时引擎按当前层数把它判成减益（PowerModel.GetTypeForAmount），
/// 但负数**不会**被归零——AllowNegative 的 power 只在恰好等于 0 时才移除。
/// 所以：
///  - 判定要用 <see cref="IsDebuff"/>（当前层数口径），不要用静态的 Type；
///  - 层数要用 <see cref="DebuffStacks"/>（取绝对值），别直接读 Amount；
///  - "减少 N 层"要用 <see cref="ReductionDelta"/>（朝 0 移动、最多 N 层），
///    不能用 -N——否则会把 -3 的减益变成 -13。
/// </summary>
public static class PowerExtensions
{
    /// <summary>
    /// 遭遇战机制型减益的类型名单——它们的 Type 是 Debuff，但层数不是"可叠层的状态"，
    /// 而是怪物自带的机制参数（HP 阈值触发器），不该计入"每层/每种减益"类效果，也不该被翻倍。
    ///
    /// 全量考察原版 123 个怪物：怪物给自己挂的减益只有 4 例——
    ///   骇鳗·尖叫 ShriekPower 70（苦战 75）、仪式兽·横冲直撞 PlowPower 150（致命 160）：
    ///   两者的 Amount 是"HP 降到该值或以下就自晕"的阈值（见各自的 AfterDamageReceived），
    ///   且 ShouldScaleInMultiplayer，多人局按 玩家数×1.1~1.3 缩放（2 人局可达 154 / 330）；
    ///   遗像·迟缓 SlowPower、瓢虫岩·失衡 ImbalancedPower 都只有 1 层、无失真，
    ///   且失衡还是玩家卡「抽骨」会施加的正经减益——故都不列入。
    ///
    /// 不用"怪物自我施加（Applier == Owner）"这类结构判定来自动识别：转嫁会把玩家身上的减益
    /// 克隆到敌人身上并沿用原 applier（ShiftBlame 里 PowerCmd.Apply(..., debuff.Applier, this)），
    /// 若该减益本来就是这只怪给玩家挂的，克隆落到它自己身上后同样满足 Applier == Owner，
    /// 易伤/虚弱/脆弱这类正牌减益就会被误判成机制。
    ///
    /// 2026-10-14 追加 <see cref="ThiefCode.Powers.WantedPosterPower"/>：盗贼「通缉令」挂在敌人身上的
    /// 赏金标记。它 Type 是 Debuff（要按减益显示），但**层数是金币数**、不是层数语义 ——
    /// 不登记的话「加深」会把赏金翻倍、「刺入伤口」会把它算成一种减益。
    /// </summary>
    private static readonly HashSet<Type> MechanicDebuffs = [typeof(ShriekPower), typeof(PlowPower), typeof(ThiefCode.Powers.WantedPosterPower)];

    /// <summary>
    /// **资源型 power**：层数可正可负，但负数只是资源的另一侧，**不是减益**。
    ///
    /// 引擎的 <c>PowerModel.GetTypeForAmount</c> 对「Counter + AllowNegative + 负数」一律返回 Debuff
    /// （为了把负数力量/敏捷当减益），但它**不是虚方法**、没法按 power 覆写 ——
    /// 所以凡是要按减益处理的地方，必须在判定出口把资源型 power 摘出去。
    ///
    /// 目前只有 <see cref="GloryPower"/>（荣耀）：负荣耀是"攻击伤害 +10%/层"的增益侧，
    /// 不是减益——不摘出去的话「转嫁」会把它搬给敌人、「净除」会把它清回 0、
    /// 血铠/采集组织/巫毒娃娃这类"受到减益时"的 power 会在失去荣耀时误触发。
    /// </summary>
    private static readonly HashSet<Type> ResourcePowers = [typeof(GloryPower)];

    /// <summary>资源型 power（层数为负也不当减益，见 <see cref="ResourcePowers"/>）。</summary>
    public static bool IsResourcePower(this PowerModel power)
    {
        return ResourcePowers.Contains(power.GetType());
    }

    /// <summary>按"当前层数"判定是否为减益（负数力量/敏捷算减益——与原版 ArtifactPower 同款口径；荣耀除外）。</summary>
    public static bool IsDebuff(this PowerModel power)
    {
        return !power.IsResourcePower() && power.TypeForCurrentAmount == PowerType.Debuff;
    }

    /// <summary>是否遭遇战机制型减益（不计入减益统计、不被翻倍）。</summary>
    public static bool IsMechanicDebuff(this PowerModel power)
    {
        return MechanicDebuffs.Contains(power.GetType());
    }

    /// <summary>
    /// 按"本次增量"判定是否属于施加减益（负数增量 + AllowNegative 的力量/敏捷也算；荣耀除外）。
    ///
    /// 额外排除两类**不是「获得减益」的层数变化**（AllowNegative 的减益，典型是缩小
    /// <c>ShrinkPower</c>——缩小甲虫给的是 **-1 层 = 无限缩小**）：
    ///
    ///  1. **正层数被扣**（回合末自然衰减 / 净除）：增量 &lt; 0、结算后仍 &gt;= 0。
    ///     不排除的话，反射类效果（以毒攻毒 / 巫毒傀儡等）会把扣层当加层反射，
    ///     在目标身上克隆出 **-1 层的无限缩小**，永远不消失（2026-12-06 作者报：以毒攻毒 + 缩小甲壳）。
    ///  2. **负层数被抬回 0**（净除/清减益把无限缩小清掉）：增量 &gt; 0、结算后仍 &lt;= 0。
    ///     这一路 2026-12-09 才补：缩小甲虫给玩家挂 -1 层缩小，净除 `ModifyAmount(+1)` 把它清成 0，
    ///     `GetTypeForAmount(+1)` 对 Debuff 返回 Debuff → 被以毒攻毒当成"获得缩小"反弹给了怪。
    ///     注意结算后层数取的是 `power.Amount`（`PowerCmd.ModifyAmount` 先 `SetAmount` 再发钩子）。
    ///
    /// 只有真正朝负方向加深（新层数 &lt; 0，如缩小甲虫再给一次 -1）才照常算减益。
    /// </summary>
    public static bool IsDebuffAmount(this PowerModel power, decimal amount)
    {
        if (power.IsResourcePower()) return false;

        // 朝 0 方向的层数变化 = 衰减/被清除，不是施加减益（只对 AllowNegative 的减益成立；
        // 负数力量/敏捷的 Type 是 Buff，不会走进来）。
        if (power.Type == PowerType.Debuff && power.AllowNegative)
        {
            if (amount < 0m && power.Amount >= 0m) return false;   // 正层数被扣
            if (amount > 0m && power.Amount <= 0m) return false;   // 负层数被抬回 0
        }

        return power.GetTypeForAmount(amount) == PowerType.Debuff;
    }

    /// <summary>减益的有效层数：负数力敏按绝对值算。</summary>
    public static decimal DebuffStacks(this PowerModel power)
    {
        return Math.Abs(power.Amount);
    }

    /// <summary>
    /// "减少 N 层减益"对应的增量：朝 0 移动、最多 N 层，绝不越过 0。
    /// 普通减益（易伤 4 → -4、中毒 15 → -10）行为与直接减 N 一致；
    /// 负数力敏则是 -3 → +3（归零移除）、-13 → +10（变成 -3），
    /// 并且临时减益（如延缓）不会被推成负数——避免其镜像钩子反向补出力量。
    /// </summary>
    public static decimal ReductionDelta(this PowerModel power, decimal amount)
    {
        return Math.Clamp(-(decimal)power.Amount, -amount, amount);
    }

    /// <summary>
    /// 临时减益（延缓类）镜像出来的内层力量/敏捷的**类型集合**。
    /// 这类减益由「wrapper + 镜像内层」两半组成：wrapper 的层数变化会经其镜像钩子
    /// 自动同步到内层，所以批量处理减益时应**跳过镜像层、只处理 wrapper**——
    /// 两半各处理一次会让 wrapper 空转，回合末返还属性时凭空多出力量/敏捷
    /// （原版 UnsettlingLamp 同款规避）。
    /// </summary>
    public static HashSet<Type> MirroredStatTypes(this Creature creature)
    {
        return creature.Powers.OfType<ITemporaryPower>()
            .Select(temporary => temporary.InternallyAppliedPower.GetType())
            .ToHashSet();
    }
}
