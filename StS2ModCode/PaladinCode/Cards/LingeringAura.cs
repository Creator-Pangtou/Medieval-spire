using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 持续光环（Lingering Aura）——稀有技能：1（0）费，光环，消耗。
/// 光环效果：其他光环延长 1 回合；持续光环自身不延长。
///
/// 同名牌重打会顶掉旧的，所以场上始终只有一张持续光环，
/// 不存在两张持续光环互相无限延长的情况。
/// 触发顺序按光环队列从左到右；它给其他光环 +1 回合后，其他光环再正常递减。
/// </summary>
public sealed class LingeringAura : PaladinAuraCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [PaladinKeywords.Aura, CardKeyword.Exhaust];

    public LingeringAura()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        var pile = AuraPile.Aura.GetPile(Owner);
        foreach (CardModel other in pile.Cards)
        {
            if (other == this || other is LingeringAura) continue;

            if (other is PaladinAuraCard aura)
            {
                aura.RemainingTurns += 1;
                continue;
            }

            if (GenericAura.StateFor(other) is { } state)
            {
                state.RemainingTurns += 1;
            }
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
