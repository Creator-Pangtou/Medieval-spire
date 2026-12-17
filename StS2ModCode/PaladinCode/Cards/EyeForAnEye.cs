using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 以眼还眼（Eye for an Eye）——罕见攻击：1 费，
/// **荣耀为负时**对所有敌人造成 11(15) 点伤害；荣耀不为负则无事发生。
/// </summary>
public sealed class EyeForAnEye : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [PaladinKeywords.Glory];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(11m, ValueProp.Move)
    ];

    public EyeForAnEye()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.GetPower<GloryPower>() is not { } glory || glory.Amount >= 0) return;
        if (Owner.Creature.CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
