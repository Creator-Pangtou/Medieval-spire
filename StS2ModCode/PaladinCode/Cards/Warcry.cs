using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 怒号（Warcry）——罕见能力：1 费。
/// 你每花费 4 点能量，就对所有敌人造成 8（11）点伤害。
///
/// 计数 power 照本体「环绕轨道」<c>OrbitPower</c>：**每个副本是一个独立实例**
/// （`PowerInstanceType.Instanced`），各自累计花费的能量、到 4 点触发一次；
/// 图标上的层数显示"还差几点能量"（`DisplayAmount = 4 - 已花费 % 4`）。
/// 伤害存进该实例的 Amount（7 / 升级 10），所以同一张卡升级与否可以并存。
/// </summary>
public sealed class Warcry : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        // 实际伤害走 ValueProp.Unpowered（见 WarcryPower），卡面预览必须同口径，
        // 否则 DamageVar(ValueProp.Move) 会把力量 / 荣耀等加成算进卡面数字（2026-11-11 修复）。
        new DamageVar(8m, ValueProp.Unpowered),
        new EnergyVar(4)
    ];

    public Warcry()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<WarcryPower>(
            choiceContext, Owner.Creature, DynamicVars.Damage.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);
}
