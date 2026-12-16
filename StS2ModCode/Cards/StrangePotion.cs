using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 奇异药水（Strange Potion）——X 费技能，罕见卡。
/// 获得 X（X+1）种增益各 2 层。
/// 增益池 11 种：力量/敏捷/再生/人工制品/荆棘/韧性(Plating)/专注(Focus)/润滑(Lubricate)
/// /活力(Vigor)/仪式(Ritual)/技巧(Finesse)。池定义在 <see cref="RandomPowerPools"/>（单一来源）。
/// </summary>
public sealed class StrangePotion : StS2Card
{
    private const int _stacksPerType = 2;

    private const string _bonusKey = "Bonus";

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_bonusKey, 0m)
    ];

    public StrangePotion()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //X 值 = 消耗的能量数（含 Chemical X 类修正）；升级额外 +1 种（DynamicVars——
        //不用 IsUpgraded：模组卡该属性不可靠（原版也会被误判为升级，导致原版也 +1）。
        int types = ResolveEnergyXValue() + (int)DynamicVars[_bonusKey].BaseValue;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //从增益池中随机抽"种类数"次（可重复），每种 2 层。RNG 走共享流保证 lockstep 确定性。
        //池定义在 RandomPowerPools（单一来源：奇异药水/听诊器/剔除 共用，别再各自维护 switch）。
        for (int i = 0; i < types; i++)
        {
            Creature self = Owner.Creature;
            int pick = combatState.RunState.Rng.CombatCardSelection.NextInt(RandomPowerPools.BuffPoolSize);
            await RandomPowerPools.ApplyBuff(choiceContext, self, pick, _stacksPerType, self, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：增益种类 +1。
        DynamicVars[_bonusKey].UpgradeValueBy(1m);
    }
}
