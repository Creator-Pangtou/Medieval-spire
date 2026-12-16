using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 训诫（Admonition）——罕见技能：1 费，**消耗**。
/// **你每有一张手牌，就使一名（所有）敌人在本回合失去 1 点力量。**
///
/// · 基础：对目标敌人失去「手牌数」点力量；升级：对所有敌人各失去「手牌数」点；
/// · **升级后不再需要指定目标**：`TargetType` 随升级切到 `AllEnemies`
///   （卡面已经写「所有敌人」，再让玩家点一个目标没有意义；2026-12-07 作者口径）；
/// · 用 TemporaryStrengthLossPower（借条，敌方回合末归还）✅"本回合"；
/// · 结算时这张牌已经离手（在 Play 堆），所以手牌数不含自己；卡面同口径（`c != card`）。
///
/// 卡面照本体「扯碎」TearAsunder：**基础文案不含实时数字**，战斗中的当前值用
/// `{InCombat:…|}` 条件括号追加（`（当前{CalculatedHands:diff()}）`）——
/// 卡牌奖励 / 百科 / 牌组预览都不在战斗中，括号整段不显示，只看到原始版
/// （2026-11-30 作者口径，与法力涌动/答卷/魔力药剂同一做法）。
/// </summary>
public sealed class Admonition : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>基础单体指向；升级后是「所有敌人」，不再需要（也不应该）选目标。</summary>
    public override TargetType TargetType
        => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromPower<StrengthPower>()]);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedHands").WithMultiplier(
            (card, _) => !card.IsCanonical && card.Owner is { } owner
                ? PileType.Hand.GetPile(owner).Cards.Count(c => c != card)
                : 0m)
    ];

    public Admonition()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        decimal loss = PileType.Hand.GetPile(owner).Cards.Count;
        if (loss <= 0m) return;

        if (!IsUpgraded)
        {
            //基础版是单体指向，必须有目标。
            if (cardPlay.Target is not { } target) return;

            TemporaryStrengthLossPower? power = await PowerCmd.Apply<TemporaryStrengthLossPower>(
                choiceContext, target, loss, owner.Creature, this);
            MarkOrigin(power);
            return;
        }

        //升级版 TargetType = AllEnemies，cardPlay.Target 为 null，直接对全体结算。
        foreach (Creature enemy in state.HittableEnemies)
        {
            if (!enemy.IsAlive) continue;

            TemporaryStrengthLossPower? power = await PowerCmd.Apply<TemporaryStrengthLossPower>(
                choiceContext, enemy, loss, owner.Creature, this);
            MarkOrigin(power);
        }
    }

    /// <summary>借条默认显示摄念夺识的标题；训诫用的时候改成自己的。</summary>
    private void MarkOrigin(TemporaryStrengthLossPower? power)
    {
        if (power is not null)
        {
            power.OriginCard = this;
        }
    }
}
