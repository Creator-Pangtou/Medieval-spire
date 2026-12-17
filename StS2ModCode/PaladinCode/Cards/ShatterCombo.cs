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

using MedievalSpire.CardEffects;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 碎甲连击（Shatter Combo）——罕见攻击：1 费。
/// 造成 2（4）点伤害 2 次；每层**正**荣耀使每段额外 +3 伤害，每层**负**荣耀使额外 +1 段。
///
/// 伤害用 <see cref="CalculatedDamageVar"/>：合计 = CalculationBase(2/4) + ExtraDamage(3) × 正荣耀层数；
/// 段数用自定义 <see cref="HitCountVar"/>：合计 = HitBase(2) + CalculationExtra(1) × 负荣耀层数。
/// （两套计算共用 CalculationBase 会互相污染，所以段数单独覆写 GetBaseVar 取 "HitBase"。）
/// 卡面 `{CalculatedDamage:diff()}` / `{CalculatedHits:diff()}` 会随荣耀实时刷新并标绿。
/// 典范模型（图鉴等）没有 Owner/战斗状态 → 返回基础值。
/// </summary>
public sealed class ShatterCombo : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Glory)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(2m),
        new ExtraDamageVar(3m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) => card.IsCanonical ? 0m : Math.Max(0m, GloryAmount(card))),
        new DynamicVar("HitBase", 2m),
        new CalculationExtraVar(1m),
        new HitCountVar().WithMultiplier(
            (CardModel card, Creature? _) => card.IsCanonical ? 0m : Math.Max(0m, -GloryAmount(card)))
    ];

    public ShatterCombo()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        int hits = (int)((CalculatedVar)DynamicVars["CalculatedHits"]).Calculate(target);
        if (hits <= 0) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay)
            .Targeting(target)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .Flourish(Motif.Shatter, hits, GloryAmount(this))
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(2m);

    /// <summary>拥有者当前的荣耀层数（正负都可，调用方自己取正/负部分）。</summary>
    private static decimal GloryAmount(CardModel card)
        => card.Owner?.Creature?.GetPower<GloryPower>()?.Amount ?? 0m;

    /// <summary>
    /// 段数变量：基础取 <c>HitBase</c>（固定 2 段，升级不改），额外部分是每层负荣耀 +1 段。
    /// 必须单独覆写基础取值——CalculatedDamageVar 用的是共享的 CalculationBase（升级会 +2）。
    /// </summary>
    private sealed class HitCountVar : CalculatedVar
    {
        public HitCountVar()
            : base("CalculatedHits")
        {
        }

        protected override DynamicVar GetBaseVar()
            => ((CardModel)_owner!).DynamicVars["HitBase"];
    }
}
