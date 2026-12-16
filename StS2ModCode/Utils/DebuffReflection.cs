using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Utils;

/// <summary>
/// 「把减益反射/转嫁给别的生物」时**不该反射**的减益名单（巫毒傀儡 / 以毒攻毒共用）。
///
///  · <see cref="HexPower"/>（女巫「诅咒」）、<see cref="TangledPower"/>（缠绕）、
///    <see cref="DampenPower"/>（压制）、<see cref="RingingPower"/>（铁环）、
///    <see cref="ConfusedPower"/>（混乱）、<see cref="SmoggyPower"/>（烟霾）：
///    机制只在玩家抽牌/出牌流程里成立，落到敌方单位身上只会留下永不生效的图标（甚至 NRE）；
///  · <see cref="TheGambitPower"/>（孤注一掷）：转给敌人会**秒杀对方**
///    （2026-12-02 作者实测：转嫁把这张 power 甩出去即直接杀敌），属于数值作弊，排除。
///
/// ⚠️ 与 <see cref="DebuffTransfer.NonTransferableDebuffs"/> 是**两张清单、用途不同**：
/// 那张还包含"层数是机制参数"的遭遇战减益（转身/束缚/触痛）——它们转过去只是不生效；
/// 这张只收"反射会造成异常或秒杀"的。新增反射类效果时**只认这张清单**，别再各抄一份。
/// </summary>
internal static class DebuffReflection
{
    private static readonly HashSet<Type> NonReflectable =
    [
        typeof(HexPower), typeof(TangledPower), typeof(DampenPower), typeof(RingingPower),
        typeof(ConfusedPower), typeof(SmoggyPower),
        typeof(TheGambitPower)
    ];

    /// <summary>这个减益能不能反射到别的生物身上。</summary>
    public static bool CanReflect(PowerModel power) => !NonReflectable.Contains(power.GetType());
}
