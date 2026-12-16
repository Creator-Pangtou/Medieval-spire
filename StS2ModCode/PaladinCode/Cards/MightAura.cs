using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 巨力光环（Might Aura）——罕见技能：1 费，光环，消耗。
/// 光环效果：获得 2 点力量。升级后移除「消耗」。
/// </summary>
public sealed class MightAura : PaladinAuraCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [PaladinKeywords.Aura, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public MightAura()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        // 力量 2 → 1。
        await PowerCmd.Apply<StrengthPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>「光环普照」：真实触发时队友也各获得 1 点力量。</summary>
    public override async Task TriggerAuraOnAllies(PlayerChoiceContext choiceContext)
    {
        foreach (Creature ally in AlliedPlayers)
        {
            await PowerCmd.Apply<StrengthPower>(
                choiceContext, ally, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Exhaust);
}
