using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.ScholarArcana.Entry;
using System;
using System.Collections.Generic;
using System.Linq;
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
/// 五彩魔弹（Prismatic Missile）——**稀有**攻击（2026-11-25 由罕见升稀有），**法术**：5 费（受智慧影响；同日由 4 费改 5 费），
/// 造成 8（11）+智慧 点伤害、获得 8（11）+智慧 点格挡、**获得 1+智慧 点能量**、抽 1+智慧 张牌。
/// （2026-11-29 作者重新设计：原「获得 1+智慧 点法力」改为获得能量。）
///
/// 费用 = 5 − 智慧（最低 0），卡面数字染蓝（<see cref="WisdomAffectsCost"/>）。
/// 伤害与格挡共用 `CalculationBase`（都是 8/11），各自的乘数走 ExtraDamage / CalculationExtra；
/// 抽牌用 <see cref="WisdomScaledVar"/> 挂独立的基础值键。
/// </summary>
public sealed class PrismaticMissile : ScholarCard
{
    public override bool WisdomAffectsCost => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(8m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(WisdomMultiplier),
        new CalculationExtraVar(1m),
        new CalculatedBlockVar(ValueProp.Move).WithMultiplier(WisdomMultiplier),
        new DynamicVar("DrawBase", 1m),
        new WisdomScaledVar("CalculatedDraw", "DrawBase").WithMultiplier(WisdomMultiplier),
        new DynamicVar("EnergyBase", 1m),
        new ScholarEnergyVar("CalculatedEnergy", "EnergyBase").WithMultiplier(WisdomMultiplier)
    ];

    public PrismaticMissile()
        : base(5, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    /// <summary>费用 = 原费用 − 智慧，最低 0。</summary>
    public override bool TryModifyEnergyCostInCombat(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this) return false;

        decimal wisdom = WisdomOf(this);
        if (wisdom <= 0m) return false;

        decimal reduced = Math.Max(0m, originalCost - wisdom);
        if (reduced == originalCost) return false;

        modifiedCost = reduced;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithCastEffect(Fx.PrismaticMissile, Fx.PrismHit, target)
            .Execute(choiceContext);

        decimal block = ((CalculatedVar)DynamicVars["CalculatedBlock"]).Calculate(null);
        if (block > 0m)
        {
            await CreatureCmd.GainBlock(owner.Creature, block, ValueProp.Move, cardPlay);
        }

        int energy = ((ScholarEnergyVar)DynamicVars["CalculatedEnergy"]).Amount;
        if (energy > 0)
        {
            await PlayerCmd.GainEnergy(energy, owner);
        }

        int draw = (int)((CalculatedVar)DynamicVars["CalculatedDraw"]).Calculate(null);
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(3m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
