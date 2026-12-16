using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 连续戳击（Poke Venom Hits）——1 费攻击，普通卡。
/// 造成 3（4）点伤害 3 次。熟练：每次打出后攻击次数 +1（本场战斗累计）。
/// </summary>
public sealed class PokeVenomHits : StS2Card
{
    private const string _hitsKey = "Hits";

    private int _extraHitsFromPlays;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new DynamicVar(_hitsKey, 3m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public PokeVenomHits()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount((int)DynamicVars[_hitsKey].BaseValue)
            .FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //熟练：次数 +1（精益求精则多触发一次，本场战斗累计）。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            DynamicVars[_hitsKey].BaseValue += 1m;
            _extraHitsFromPlays++;
        }
    }

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars[_hitsKey].BaseValue += _extraHitsFromPlays;
    }

    protected override void OnUpgrade()
    {
        //升级：每次伤害 3→4。
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}