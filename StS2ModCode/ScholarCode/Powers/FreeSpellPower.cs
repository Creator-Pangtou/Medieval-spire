using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 预备引导（Preparatory Guidance）的附赠：**你打出的下一张法术牌耗能变为 0**。
///
/// 严格照抄本体 <c>FreeSkillPower</c> 的写法：
///   · `TryModifyEnergyCostInCombatLate` 把手牌/出牌区的**法术牌**费用改成 0；
///   · `BeforeCardPlayed` 里遇到第一张这样的法术就减一层（归 0 自动移除）。
/// 判据是「法术」关键词（<see cref="SpellRules.IsSpell"/>），所以抄录给本体卡挂的
/// 法术词条也算；层数可叠加（多张预备引导 → 接下来多张法术免费）。
/// </summary>
public sealed class FreeSpellPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyEnergyCostInCombatLate(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card.Owner.Creature != Owner) return false;
        if (!SpellRules.IsSpell(card)) return false;
        if (card.Pile?.Type is not (PileType.Hand or PileType.Play)) return false;

        modifiedCost = 0m;
        return true;
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner) return;
        if (!SpellRules.IsSpell(cardPlay.Card)) return;
        if (cardPlay.Card.Pile?.Type is not (PileType.Hand or PileType.Play)) return;

        await PowerCmd.Decrement(this);
    }
}
