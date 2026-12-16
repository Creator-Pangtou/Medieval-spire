using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.ScholarArcana.Entry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 炎爆术（Pyroblast）——罕见攻击：**5 费**（受智慧影响），**法术**。造成 24（32）点伤害。
///
/// · 费用 = 印刷费用 − 智慧层数，最低 0；**卡面费用数字染蓝**（受智慧影响的数值统一蓝色，
///   见 <c>Patches/WisdomCostColorPatch</c> / <see cref="WisdomAffectsCost"/>）；
/// · **智慧对伤害的倍率本身也受智慧影响**（设计稿 2026-12-07 的 `*5*`）：
///   每点智慧的加成 = 5 + 智慧，伤害 = 24（32）+（5 + 智慧）× 智慧；
///   卡面蓝字 `{CalculatedDamage:diff()}`，描述里的倍率 `{CalculatedMultiplier:diff()}` 同步显示；
/// · 额外挂「智慧」的 hover（作者要求同步添加）。
///
/// 费用实现走 <see cref="TryModifyEnergyCostInCombat"/>（神圣打击同款）：这是"费用"的全局计算入口，
/// 手牌数字、出牌校验、实际扣费读的都是同一个值，所以不需要额外补丁。
/// 注意**别在这里做透支**——透支统一由 <c>SpellOverdraftPatch</c> 在资源校验层放行，
/// 两套逻辑互不干扰：费用降为 0 时自然够付，不会记枯竭。
/// </summary>
public sealed class Pyroblast : ScholarCard
{
    /// <summary>设计稿 `*5*` 的基础倍率：实际倍率 = 本值 + 智慧。</summary>
    private const decimal WisdomMultiplierBase = 5m;

    /// <summary>费用受智慧影响（卡面数字染蓝 + 本类里的降价钩子）。</summary>
    public override bool WisdomAffectsCost => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(24m),
        new CalculationExtraVar(1m),
        new ExtraDamageVar(WisdomMultiplierBase),
        new DynamicVar("MultiplierBase", WisdomMultiplierBase),
        new WisdomScaledVar("CalculatedMultiplier", "MultiplierBase").WithMultiplier(WisdomMultiplier),
        new PyroblastDamageVar()
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)]);

    public Pyroblast()
        : base(5, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    /// <summary>费用 = 原费用 − 智慧，最低 0。只作用于这张牌自己。</summary>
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

    internal float VisualBonus => (float)(WisdomMultiplier(this, null) * DamagePerWisdom(this));

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithCastEffect(Fx.Pyroblast, Fx.PrismHit, target)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(8m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);

    /// <summary>每点智慧的伤害加成 = 5 + 智慧（设计稿 `*5*`）。</summary>
    private static decimal DamagePerWisdom(CardModel card)
        => WisdomMultiplierBase + (card.IsCanonical ? 0m : WisdomOf(card));

    /// <summary>
    /// 伤害变量：`Calculate = CalculationBase + ExtraVar × 智慧`，
    /// 把 ExtraVar 换成「5 + 智慧」→ 伤害 = 24（32）+（5 + 智慧）× 智慧。
    /// 基础值键/倍率键与普通 <see cref="CalculatedDamageVar"/> 一致，预览与实际共用同一条公式。
    /// </summary>
    private sealed class PyroblastDamageVar : CalculatedDamageVar
    {
        public PyroblastDamageVar()
            : base(ValueProp.Move)
        {
            WithMultiplier(WisdomMultiplier);
        }

        protected override DynamicVar GetExtraVar()
            => new CalculationExtraVar(DamagePerWisdom((CardModel)_owner!));
    }
}
