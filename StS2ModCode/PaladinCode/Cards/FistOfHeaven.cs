using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.PaladinRadiance.Entry;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 天堂之拳（Fist of Heaven）——罕见攻击：1 费，对所有敌人 2 段。
/// 每段造成 5（6）点伤害；**每 1 点韧性再 +1 点伤害**（卡面用 {CalculatedDamage} 实时显示）。
///
/// 伤害 = CalculationBase(5/6) + ExtraDamage(1) × 韧性层数；
/// 韧性读 <see cref="TenacityPower"/> 的当前层数（临时韧性借条也真加在这上面，天然算入）。
/// 典范模型（图鉴等）返回 0 加成。段数固定 2（`WithHitCount(2)`）。
/// </summary>
public sealed class FistOfHeaven : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(5m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) => card.IsCanonical ? 0m : TenacityAmount(card))
    ];

    public FistOfHeaven()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitCount(2)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .WithProjectileEffect(Fx.FistOfHeaven, Fx.Hit, 0.1f, 0.15f)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(1m);

    /// <summary>拥有者当前的韧性层数（含临时韧性）。</summary>
    private static decimal TenacityAmount(CardModel card)
        => card.Owner?.Creature?.GetPower<TenacityPower>()?.Amount ?? 0m;
}
