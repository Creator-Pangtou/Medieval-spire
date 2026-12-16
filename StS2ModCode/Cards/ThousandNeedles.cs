using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Vfx;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 千针（Thousand Needles）——1 费攻击，稀有卡。
/// 对所有敌人造成 1 点伤害 7（8）次。无消耗词条。
/// </summary>
public sealed class ThousandNeedles : StS2Card
{
    private const string _hitsKey = "Hits";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(1m, ValueProp.Move),
        new DynamicVar(_hitsKey, 7m)
    ];

    public ThousandNeedles()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        SfxCmd.Play("event:/sfx/characters/silent/silent_dagger_spray");
        int wave = 0;
        int hits = (int)DynamicVars[_hitsKey].BaseValue;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).WithHitCount(hits)
            .FromCard(this, cardPlay).TargetingAllOpponents(combatState)
            .WithAttackerAnim("Attack", 11f / 24f).OnlyPlayAnimOnce()
            .BeforeDamage(() => NeedleVolleyVfx.FireAsync(Owner.Creature, combatState.HittableEnemies, wave++))
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        //升级：段数 7→8。
        DynamicVars[_hitsKey].UpgradeValueBy(1m);
    }
}
