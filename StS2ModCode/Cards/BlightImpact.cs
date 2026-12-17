using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Powers;

using MedievalSpire.CardEffects;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 荒疫冲击（Blight Impact）——10（动态降费）费攻击，罕见卡。
/// 对所有敌人造成 20（24）点伤害。场上每有一种减益，此牌费用 -2。
/// 动态费用通过 TryModifyEnergyCostInCombat 钩子实时计算（参考女妖之嚎风格的场内变费）。
/// </summary>
public sealed class BlightImpact : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move)
    ];

    public BlightImpact()
        : base(10, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    //实时统计全场所有生物（含自己）身上减益的种类数（去重、排除临时力量类）。
    private static int CountDebuffKinds(Creature? owner)
    {
        if (owner?.CombatState == null) return 0;

        return owner.CombatState.Creatures
            .SelectMany(c => c.Powers)
            .Where(p => p.IsDebuff() && p is not ITemporaryPower)
            .Select(p => p.Id)
            .Distinct()
            .Count();
    }

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        //只对本卡生效（该钩子会被用于遍历中的每一张卡）。
        if (card != this)
        {
            modifiedCost = originalCost;
            return false;
        }

        modifiedCost = originalCost - 2m * CountDebuffKinds(Owner.Creature);
        if (modifiedCost < 0) modifiedCost = 0;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        // FromCard already plays the caster attack before the beam launches.

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).TargetingAllOpponents(combatState)
            .Volley(Motif.Blight)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 20→24。
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
