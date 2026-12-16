using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 坚定打击（Steadfast Strike）——普通攻击：造成 9(11) 点伤害，
/// **1 回合内**获得 3(4) 点韧性。
///
/// 临时韧性走 <see cref="OneTurnTenacityPower"/>：真数值加在
/// <see cref="TenacityPower"/> 上，**撑过敌方回合，在你下回合开始时扣回**
/// （所以敌方攻击时韧性仍然生效）。升级同时抬伤害与临时韧性。
/// </summary>
public sealed class SteadfastStrike : PaladinCard
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PaladinKeywords.Tenacity];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new PowerVar<TenacityPower>(3m)
    ];

    public SteadfastStrike()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await PowerCmd.Apply<OneTurnTenacityPower>(
            choiceContext, Owner.Creature, DynamicVars["TenacityPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["TenacityPower"].UpgradeValueBy(1m);
    }
}
