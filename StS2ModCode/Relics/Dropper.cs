using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 滴管（Dropper）——瘟疫医生的普通遗物，对标原版猎手的扭曲漏斗（Twisted Funnel）。
/// 战斗开始时，给予所有敌人 {PlaguePower} 层疫病。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class Dropper : StS2Relic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlaguePower>(6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    /// <summary>
    /// 战斗开始时，对当前战斗所有存活敌人施加疫病。
    /// BeforeCombatStart 时战斗已建立，可安全遍历 CombatState.Creatures；
    /// Apply 为串行 await，无并发风险（同 PlaguePower 死亡传播）。
    /// </summary>
    public override async Task BeforeCombatStart()
    {
        Flash();

        var combat = Owner.Creature.CombatState;
        if (combat == null) return;

        foreach (Creature enemy in combat.Creatures.Where(c => c.Side == CombatSide.Enemy && c.IsAlive).ToList())
        {
            await PowerCmd.Apply<PlaguePower>(new ThrowingPlayerChoiceContext(), enemy, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, null);
        }
    }
}
