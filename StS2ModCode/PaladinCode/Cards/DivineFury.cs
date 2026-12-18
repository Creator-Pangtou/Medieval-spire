using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神圣愤怒（Divine Fury）——稀有攻击：1（0）费。
/// 抽 1 张**攻击牌**，造成它所能造成的伤害（本牌本身只有一段）。
///
/// 伤害口径照本体「痛殴」（Thrash）的附加伤害逻辑：
/// 抽到的牌有 `CalculatedDamage` 就用它 `Calculate(target)`，否则取 `Damage.BaseValue`。
///
/// 抽牌是**真正的抽牌动作**（不是"加入手牌"）：走和 <c>CardPileCmd.Draw</c> 同一条管线——
/// `Hook.ShouldDraw` 防抽牌 → 从抽牌堆挑第一张攻击牌 → 进手 → `History.CardDrawn` →
/// `Hook.AfterCardDrawn` → `card.InvokeDrawn()`。所以触发"抽到某牌时"的效果
/// （例如吟游诗人的乐曲自动打出）都会正常响应。
///
/// **抽牌堆里没有攻击牌时会先触发一次洗牌**（<c>CardPileCmd.Shuffle</c>：弃牌堆与抽牌堆
/// 一起重洗，走 `Rng.Shuffle`、触发 `AfterShuffle`，多人两端一致），洗完再找一次；
/// 还没有就按 0 伤害结算。注意这与本体"抽牌堆空了才洗"不同：这里是**按"有没有攻击牌"**
/// 决定洗不洗。
/// </summary>
public sealed class DivineFury : PaladinCard
{
    public DivineFury()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        CardModel? drawn = await DrawAttackAsync(choiceContext);
        decimal damage = 0m;
        if (drawn is not null)
        {
            if (drawn.DynamicVars.ContainsKey("CalculatedDamage"))
            {
                damage = drawn.DynamicVars.CalculatedDamage.Calculate(target);
            }
            else if (drawn.DynamicVars.ContainsKey("Damage"))
            {
                damage = drawn.DynamicVars.Damage.BaseValue;
            }
        }

        await Attack(damage, cardPlay)
            .Targeting(target)
            .BorrowLight(drawn)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);

    /// <summary>
    /// 从抽牌堆抽第一张攻击牌（走完整抽牌管线）。
    /// 抽牌堆里没有攻击牌时**先洗一次牌**（弃牌堆并回抽牌堆）再找；还没有就返回 null。
    /// </summary>
    private async Task<CardModel?> DrawAttackAsync(PlayerChoiceContext choiceContext)
    {
        if (CombatManager.Instance.IsOverOrEnding) return null;
        if (Owner.Creature.CombatState is not { } combatState) return null;

        if (!Hook.ShouldDraw(combatState, Owner, false, out AbstractModel? modifier))
        {
            if (modifier != null)
            {
                await Hook.AfterPreventingDraw(combatState, modifier);
            }

            return null;
        }

        CardPile hand = PileType.Hand.GetPile(Owner);
        if (hand.Cards.Count >= CardPile.MaxCardsInHand) return null;

        CardModel? card = FindAttackInDrawPile();
        if (card is null)
        {
            // 抽牌堆没有攻击牌 → 触发一次洗牌（弃牌堆 + 抽牌堆一起重洗），再找。
            await CardPileCmd.Shuffle(choiceContext, Owner);
            if (CombatManager.Instance.IsOverOrEnding) return null;
            card = FindAttackInDrawPile();
        }

        if (card is null) return null;

        await CardPileCmd.Add(card, hand);
        CombatManager.Instance.History.CardDrawn(combatState, card, false);
        await Hook.AfterCardDrawn(combatState, choiceContext, card, false);
        card.InvokeDrawn();
        return card;
    }

    /// <summary>抽牌堆里第一张攻击牌；没有则 null。</summary>
    private CardModel? FindAttackInDrawPile()
        => PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(c => c.Type == CardType.Attack);
}
