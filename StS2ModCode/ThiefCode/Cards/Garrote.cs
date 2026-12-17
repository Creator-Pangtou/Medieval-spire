using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;
using System.Collections.Generic;
using System.Threading.Tasks;

using MedievalSpire.CardEffects;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 绞杀（Garrote）——普通攻击：造成 6 点伤害，**每有 1 点预谋值，伤害 +2（3）**。
///
/// ## 为什么用 CalculatedDamageVar 而不是覆写 ModifyDamageAdditive
/// 这是**本体的标准路线**（原型：铁甲战士的「完美打击」`PerfectedStrike`，"每有一张打击牌 +2"）：
/// <c>CalculationBaseVar</c>（基础 6）+ <c>ExtraDamageVar</c>（每份 +2）+ <c>CalculatedDamageVar</c>
/// 用 `WithMultiplier` 给出"份数"。好处是**卡面数字、结算、升级、附魔全自动一致**，
/// 而且天然只作用于自己 —— 不存在"牌组里每张同名牌各加一次"那种全场广播问题。
///
/// ## 三个必须知道的点
///  1. `WithMultiplier` 的 lambda **不能捕获 `this`**（`CalculatedVar` 会检查 `multiplierCalc.Target`
///     是不是 `AbstractModel`，是就抛异常）—— 所以读拥有者只能走**参数** `card.Owner`，不能写 `Owner`。
///  2. `Calculate` 在**非战斗**时份数恒为 0 → 卡牌百科里只显示基础值 6，这是本体既定行为。
///  3. 伤害要传 `DynamicVars.CalculatedDamage`（不是 `Damage.BaseValue`），否则引擎不会逐目标重算。
///
/// 预谋的倍率（预谋值 ×25%）是**另一条**独立通道（`PremeditationPower.ModifyDamageMultiplicative`），
/// 两者相乘：最终 ≈ `(6 + 2×预谋值) × (1 + 0.25×预谋值) × 易伤`。
/// </summary>
public sealed class Garrote : ThiefCard
{
    public Garrote()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) => card.Owner.Creature.GetPower<PremeditationPower>()?.Amount ?? 0)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂，只有 CanonicalVars 里的才会）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .Flourish(Motif.Garrote, 1, Owner.Creature.GetPower<PremeditationPower>()?.Amount ?? 0)
            .Execute(choiceContext);
    }

    /// <summary>升级：每点预谋的加成 2 → 3（设计稿的 `+2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.ExtraDamage.UpgradeValueBy(1m);
    }
}
