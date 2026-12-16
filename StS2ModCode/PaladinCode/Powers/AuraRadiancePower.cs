using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 光环普照（Aura Radiance）的状态载体：你的**增益型光环真实触发**时，同样的增益也作用于队友。
///
/// 镜像逻辑写在四个增益光环的 <see cref="Aura.PaladinAuraCard.TriggerAuraOnAllies"/> 里
/// （振奋 / 巨力 / 神圣 / 圣愈），只由 <c>TriggerAuraAndNotify</c> 的 notifyAsTrigger 分支调用——
/// "打出光环牌结算那一次"不算（2026-11-11 口径）。
/// </summary>
public sealed class AuraRadiancePower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];
}
