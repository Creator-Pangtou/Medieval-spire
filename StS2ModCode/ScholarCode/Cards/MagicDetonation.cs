using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.ScholarArcana.Entry;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔爆术（Magic Detonation）——**魔弹术的古代之牙（超越）升级版**：
/// *2* 费攻击，**法术**；对所有敌人造成 9（11）+智慧 点伤害 2+智慧 次。
///
/// · 费用受智慧影响（*2* 费 = 2 − 智慧，最低 0，卡面染蓝）；
/// · 伤害与次数都蓝色（受智慧影响）；
/// · 稀有度 Ancient、不进卡牌奖励桶（同圣骑士/盗贼的超越卡）；
/// · 不参与战斗内随机生成（避免被法术典籍/魔匣/变形卷轴随机造出来）。
///
/// 接线：<see cref="MagicMissile.GetTranscendenceTransformedCard"/>。
/// </summary>
public sealed class MagicDetonation : ScholarCard
{
    public override bool WisdomAffectsCost => true;

    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(9m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(WisdomMultiplier),
        new CalculationExtraVar(1m),
        new DynamicVar("Hits", 2m),
        new DetonationHitsVar().WithMultiplier(WisdomMultiplier)
    ];

    public MagicDetonation()
        : base(2, CardType.Attack, CardRarity.Ancient, TargetType.AllEnemies)
    {
    }

    /// <summary>费用 = 原费用 − 智慧，最低 0（与炎爆术同款）。</summary>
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
        if (CombatState is not { } combatState) return;

        int hits = (int)((CalculatedVar)DynamicVars["CalculatedHits"]).Calculate(null);
        if (hits <= 0) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .TargetingAllOpponents(combatState)
            .WithCastEffect(Fx.PrepareDetonation, null)
            .WithProjectileEffect(Fx.MagicDetonation, Fx.Hit, 0.1f, 0.15f)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(2m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);

    /// <summary>段数 = Hits(2) + 智慧（基础值键不是共享的 CalculationBase）。</summary>
    private sealed class DetonationHitsVar : CalculatedVar
    {
        public DetonationHitsVar()
            : base("CalculatedHits")
        {
        }

        protected override DynamicVar GetBaseVar()
            => ((CardModel)_owner!).DynamicVars["Hits"];
    }
}
