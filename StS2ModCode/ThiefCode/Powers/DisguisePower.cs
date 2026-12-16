using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 变装的载体：**本回合内，每打出一张非黑色牌就获得 <see cref="PowerModel.Amount"/> 点技巧**；
/// **回合结束自动消失**（设计稿的"在本回合"）。
///
/// ## 生命周期照抄本体 `RagePower`
/// 它是"本回合有效"的标准模板：`StackType.Counter`（层数可见）+
/// 在 `AfterSideTurnEnd` 里判 `participants.Contains(Owner)` 后 `PowerCmd.Remove(this)`。
/// `PowerCmd.Remove` 不走 `ModifyAmount`、不触发层数钩子、也不需要先清零 —— 图标直接消失。
///
/// ⚠️ 回合结束钩子**双方都会触发**（自己回合与敌人回合各一次），所以必须判 `participants.Contains(Owner)`。
/// ⚠️ 模型虚方法 `AfterSideTurnEnd` 在 0.107 / 0.111 **同名同签名**（改名的只是 static 派发器
/// `Hook.AfterTurnEnd` → `Hook.AfterSideTurnEnd`，而那个我们根本不直接调）→ **不需要 `#if BETA`**。
///
/// ## 不会自触发
/// 这张 power 是在「变装」自己的 `OnPlay` 里挂上的，而同一张牌的 `AfterCardPlayed` 广播就在其后 ——
/// 所以它**看得见"变装"这一打**。但变装是盗贼牌（黑色），被非黑色判据挡掉 ✓。
/// （将来若做了"从别处挂上来"的同款 power，得照 `MonologuePower` 用 BeforeCardPlayed 记账规避。）
/// </summary>
public sealed class DisguisePower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每打出一张非黑色牌给多少点技巧。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        MedievalSpire.CardEffects.ThiefDisguise.Entry.Applied(this);
        return base.AfterApplied(applier, cardSource);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        MedievalSpire.CardEffects.ThiefDisguise.Entry.Removed(oldOwner, this);
        return base.AfterRemoved(oldOwner);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0) return;
        if (cardPlay?.Card is not { } card) return;

        //判据与「技巧」本身共用同一个静态方法，别两处各写一遍。
        if (!FinessePower.IsMyNonBlackCard(card, Owner)) return;

        await PowerCmd.Apply<FinessePower>(choiceContext, Owner, Amount, Owner, card, silent: true);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        //只在自己的回合结束时自灭（这个钩子对双方回合都会广播）。
        if (!participants.Contains(Owner)) return;

        await PowerCmd.Remove(this);
    }
}
