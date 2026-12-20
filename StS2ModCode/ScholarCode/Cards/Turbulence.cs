using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 乱流（Turbulence）——罕见攻击：**X 费**，**保留**，**【固有】升级添加**。
/// 随机对敌人造成 6 点伤害 X 次。
/// **守藏**：随机使这张牌的伤害 +3，或使这张牌的伤害次数 +1。
///
/// · X 用引擎的 `HasEnergyCostX` / `ResolveEnergyXValue()`（打出时结算一次）；
/// · 守藏的加值**永久作用于本场战斗的这张牌**（战斗克隆自带、跨战斗归零）；
///   伤害走本体的「爪击 / 重锤」写法：累积值**直接写进 `DynamicVars.Damage.BaseValue`**，
///   卡面 `{Damage:diff()}` 才会跟着涨（只记私有字段的话卡面永远显示基础值——2026-11-25 作者报的口径）；
///   私有字段 `_damageBonus` 只用来在降级重建 DynamicVars 后补回去（本体同款 `AfterDowngraded`）；
/// · 次数被 +1 后卡面要显示 `X+1`——描述里次数用 `{HitsText}`，
///   由 <see cref="AddExtraArgsToDescription"/> 每次格式化时按当前字段注入
///   （"X" 或 "X+1"；不是数值变量，所以不需要 :diff 标绿）。
/// </summary>
public sealed class Turbulence : ScholarCard
{
    private int _hitBonus;
    private int _damageBonus;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("HoardGrowth", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    /// <summary>X 费：构造费用传 -1（本体所有 X 费卡都是这个写法）。</summary>
    protected override bool HasEnergyCostX => true;

    public Turbulence()
        : base(-1, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy)
    {
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("HitsText", _hitBonus > 0 ? $"X+{_hitBonus}" : "X");
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        int hits = ResolveEnergyXValue() + _hitBonus;
        if (hits <= 0) return;

        //守藏加的伤害已经累进 `DynamicVars.Damage.BaseValue`（卡面同源），这里直接取。
        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .WithWaitBeforeHit(0.1f, 0.15f)
            .TargetingRandomOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);

    /// <summary>守藏：50/50 加伤害（+3）或加段数（+1），本场战斗永久。</summary>
    protected override Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return Task.CompletedTask;

        if (owner.RunState.Rng.CombatTargets.NextBool())
        {
            //照本体「爪击 / 重锤」：累积值直接写进 DynamicVars，卡面伤害才跟着涨。
            int growth = (int)DynamicVars["HoardGrowth"].BaseValue;
            _damageBonus += growth;
            DynamicVars.Damage.BaseValue += growth;
        }
        else
        {
            _hitBonus += 1;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 降级会按 canonical 重建 `DynamicVars`，累积的伤害会丢——降完补回去（本体爪击同款）。
    /// </summary>
    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Damage.BaseValue += _damageBonus;
    }
}
