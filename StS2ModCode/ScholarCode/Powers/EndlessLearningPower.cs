using System.Threading.Tasks;
using BaseLib.Patches.Hooks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 学无止境（Endless Learning）：**每当你的手牌达到上限时，对所有敌人造成 N 点伤害**。
///
/// 触发点用 <see cref="AfterCardChangedPiles"/>：抽牌、生成牌入手的落点都是这个钩子
/// （没有 choiceContext，按工程惯例造 <see cref="ThrowingPlayerChoiceContext"/>）。
/// 判据是「加入后手牌数 == 当前上限」——上限必须走
/// `MaxHandSizePatch.GetMaxHandSize(player, CardPile.MaxCardsInHand)`（含满腹经纶加成）；
/// 直接读 `CardPile.MaxCardsInHand` 会漏掉 `IMaxHandSizeModifier`，抽到 13 张时永远不相等。
/// 超过上限（理论上不会发生）不触发，避免一次抽 99 张时重复爆伤害。
///
/// 伤害口径同 PanachePower：`ValueProp.Unpowered`，不吃力量、不算攻击伤害。
/// </summary>
public sealed class EndlessLearningPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardChangedPiles(
        CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (Owner.Player is not { } player) return;
        if (card.Owner != player) return;
        if (card.Pile?.Type != PileType.Hand) return;

        int handCount = PileType.Hand.GetPile(player).Cards.Count;
        int maxHand = MaxHandSizePatch.GetMaxHandSize(player, CardPile.MaxCardsInHand);
        if (handCount != maxHand) return;
        if (Owner.CombatState is not { } state) return;

        Flash();
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(), state.HittableEnemies, Amount, ValueProp.Unpowered, Owner);
    }
}
