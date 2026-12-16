using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 「神圣铠甲」的可见 buff：只要这个 power 在，玩家的覆甲（<c>PlatingPower</c>）不会在
/// 回合开始衰减。真正的拦截在 <see cref="Patches.PlatingPersistencePatch"/>
/// （prefix 跳过 <c>PlatingPower.AfterSideTurnStart</c> 里的递减）。
///
/// 开关型效果，不叠加（Single）；显示为「神圣铠甲」，带覆甲的 hover 说明
/// （2026-11-11 作者要求：打出神圣铠甲时应同时出现这一个可见 power）。
/// </summary>
public sealed class PlatingPersistencePower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>()
    ];
}
