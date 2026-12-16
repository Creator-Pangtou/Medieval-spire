using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 高阶光环的格挡选项（Token，仅用于二选一界面，不会真正打出）。
/// 数值由 <see cref="AdvancedAura.TriggerAura"/> 创建后从光环本体同步。
/// 卡图复用圣骑士防御的图。
/// </summary>
public sealed class AdvancedAuraGuard : PaladinCard
{
    /// <summary>描述里提到格挡 → 自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    public override bool CanBeGeneratedInCombat => false;

    public override int MaxUpgradeLevel => 0;

    public override string PortraitPath => "defend_paladin.png".CardImagePath();

    public override string CustomPortraitPath => "defend_paladin.png".BigCardImagePath();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("Tenacity", 2m)
    ];

    public AdvancedAuraGuard()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }
}
