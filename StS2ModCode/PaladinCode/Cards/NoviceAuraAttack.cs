using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 「初阶光环」的伤害选项（Token，仅用于二选一界面，不会真正打出）。
///
/// 数值由 <see cref="Retribution.TriggerAura"/> 在创建后从光环本体同步，
/// 升级时也直接取本体当前值，所以这里不需要 OnUpgrade。
/// 卡图复用圣骑士打击的图，避免为一闪而过的选择界面新增素材。
/// </summary>
public sealed class NoviceAuraAttack : PaladinCard
{
    public override bool CanBeGeneratedInCombat => false;

    public override int MaxUpgradeLevel => 0;

    public override string PortraitPath => "strike_paladin.png".CardImagePath();

    public override string CustomPortraitPath => "strike_paladin.png".BigCardImagePath();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    public NoviceAuraAttack()
        : base(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false)
    {
    }
}
