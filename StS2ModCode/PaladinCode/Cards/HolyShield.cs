using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 盾击（Shield Bash，内部类名/entry 仍为 HolyShield/HOLY_SHIELD，只改显示名）——
/// 普通攻击：造成 6(9) 点伤害，获得 3(4) 层覆甲，消耗。
///
/// 覆甲用本体 <see cref="PlatingPower"/>（回合结束获得等量格挡，之后每回合开始减 1 层）。
/// 和荣耀的联动：覆甲在回合结束给的格挡**不是卡牌给的**，所以不吃"荣耀为正提升格挡"
/// 的加成（设计稿写的是"从卡牌中获得的格挡"）。
/// </summary>
public sealed class HolyShield : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new PowerVar<PlatingPower>(3m)
    ];

    public HolyShield()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        await PowerCmd.Apply<PlatingPower>(
            choiceContext, Owner.Creature, DynamicVars["PlatingPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["PlatingPower"].UpgradeValueBy(1m);
    }
}
