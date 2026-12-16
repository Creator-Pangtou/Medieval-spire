using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 真知灼见（True Insight）——稀有攻击：3（2）费，造成 8 点伤害。
/// **本场战斗中你每保留过 1 张牌，这张牌就额外造成 2 点伤害**
/// （同一张牌保留 3 回合算 3 次；这张牌自己被保留也计入）。
///
/// · 计数走 <see cref="AbstractModel.AfterFlush"/>：引擎弃牌后把**真正被保留的牌**
///   （`cardsToRetain`，含整手保留）交给钩子，逐张累计即可——
///   卡牌只要还在战斗牌堆里就是钩子监听者（抽牌堆/弃牌堆都会收），所以抽到之前保留的也计入；
/// · 伤害按本体「爪击 / 乱流」口径直接累进 <c>DynamicVars.Damage.BaseValue</c>，卡面实时变化；
///   <c>_retainedBonus</c> 只用于降级重建 DynamicVars 后补回（本体同款 `AfterDowngraded`）；
/// · 多人：只统计自己回合结束时的保留（`player != Owner` 直接跳过），
///   两个学者各算各的，锁步下无分叉（纯计数、不碰随机流）。
/// 升级：费用 3 → 2（伤害不变）。
/// </summary>
public sealed class TrueInsight : ScholarCard
{
    private int _retainedBonus;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    public TrueInsight()
        : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    /// <summary>
    /// 每次回合结束弃牌后：按**真正被保留的张数**累计额外伤害。
    /// 同一张牌保留 N 回合会在此被计 N 次；整手保留（稳定血清等）时整手都算。
    /// </summary>
    public override Task AfterFlush(
        PlayerChoiceContext choiceContext, Player player,
        IReadOnlyCollection<CardModel> flushedCards, IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player != Owner) return Task.CompletedTask;
        if (retainedCards.Count == 0) return Task.CompletedTask;

        int bonus = 2 * retainedCards.Count;
        _retainedBonus += bonus;
        DynamicVars.Damage.BaseValue += bonus;
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);

    /// <summary>降级会按 canonical 重建 `DynamicVars`，累计的伤害补回去（本体爪击同款）。</summary>
    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Damage.BaseValue += _retainedBonus;
    }
}
