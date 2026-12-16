using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 虹吸（Siphon）——普通攻击，**法术**：1 费，**消耗**。
/// 对所有敌人造成 6（8）点伤害，**你的手牌上限提升 1+智慧 张**（本场战斗）。
/// （2026-12-05 作者改版：原「回复 1+智慧 点生命值」改为手牌上限提升，走 <see cref="HandLimitPower"/>。）
/// </summary>
public sealed class Siphon : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new CalculationExtraVar(1m),
        new DynamicVar("HandLimitBase", 1m),
        new WisdomScaledVar("CalculatedHandLimit", "HandLimitBase").WithMultiplier(WisdomMultiplier)
    ];

    public Siphon()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        decimal handLimit = ((CalculatedVar)DynamicVars["CalculatedHandLimit"]).Calculate(null);
        if (handLimit > 0m)
        {
            await PowerCmd.Apply<HandLimitPower>(
                choiceContext, owner.Creature, handLimit, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
