using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 学无止境（Endless Learning）——稀有**能力**：2 费。
/// **每当你的手牌达到上限时，对所有敌人造成 9（12）点伤害。抽 99 张牌。**
///
/// "达到上限"的触发与伤害口径都在 <see cref="EndlessLearningPower"/>；
/// 打出时抽 99 张牌 = 把手牌直接顶到上限（引擎在满手时不再进牌），
/// 于是当回合就能触发一次（设计稿的用意）。
/// </summary>
public sealed class EndlessLearning : ScholarCard
{
    /// <summary>"抽到满"的实现值：99 张远超任何上限。</summary>
    private const int DrawAll = 99;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<EndlessLearningPower>("Damage", 9m)
    ];

    public EndlessLearning()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<EndlessLearningPower>(
            choiceContext, owner.Creature, DynamicVars["Damage"].BaseValue, owner.Creature, this);

        await CardPileCmd.Draw(choiceContext, DrawAll, owner);
    }

    protected override void OnUpgrade()
        => DynamicVars["Damage"].UpgradeValueBy(3m);
}
