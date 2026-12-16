using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 灌注（Infuse）——普通攻击：2 费，造成 10 点伤害；
/// **你每有一张已升级的卡牌，伤害 +2（3）**。
///
/// 统计口径**照本体「完美打击」PerfectedStrike**：`PlayerCombatState.AllCards` ——
/// 引擎里就是 `AllPiles.SelectMany(p => p.Cards)`，即**手牌 / 抽牌堆 / 弃牌堆 / 消耗堆 / 出牌堆**
/// 五堆的全部卡牌（完美打击数 Strike 标签，这里数 `IsUpgraded`）。
/// 用 <see cref="CalculatedDamageVar"/> 现算：每次预览/结算都重新数一遍，所以战斗中升级、
/// 抽走、消耗掉一张牌，卡面数字和实际伤害都会立刻跟着变。
/// </summary>
public sealed class Infuse : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(10m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move)
            .WithMultiplier((card, _) => card.IsCanonical ? 0m : UpgradedCount(card))
    ];

    public Infuse()
        : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.ExtraDamage.UpgradeValueBy(1m);

    /// <summary>本场战斗里已升级的卡牌张数。</summary>
    private static decimal UpgradedCount(CardModel card)
    {
        if (card.Owner?.PlayerCombatState is not { } state) return 0m;
        return state.AllCards.Count(c => c.IsUpgraded);
    }
}
