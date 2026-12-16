using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 「初阶光环」的格挡选项（Token，仅用于二选一界面，不会真正打出）。
///
/// 数值由 <see cref="Retribution.TriggerAura"/> 在创建后从光环本体同步，
/// 升级时也直接取本体当前值，所以这里不需要 OnUpgrade。
/// 卡图复用圣骑士防御的图。
/// </summary>
public sealed class NoviceAuraGuard : PaladinCard
{
    /// <summary>描述里提到格挡 → 自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    public override bool CanBeGeneratedInCombat => false;

    public override int MaxUpgradeLevel => 0;

    public override string PortraitPath => "defend_paladin.png".CardImagePath();

    public override string CustomPortraitPath => "defend_paladin.png".BigCardImagePath();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

    public NoviceAuraGuard()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }
}
