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
/// 圣愈光环（Healing Aura）——稀有技能：2 费，光环，消耗，虚无（升级后移除「虚无」）。
/// 光环效果：获得 2 层再生，获得 2 层覆甲。
///
/// 两层 power 走正常的 <see cref="PowerCmd.Apply"/>，在光环触发时实时结算。
/// </summary>
public sealed class HealingAura : PaladinAuraCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [PaladinKeywords.Aura, CardKeyword.Exhaust, CardKeyword.Ethereal];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>(),
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    public HealingAura()
        // 费用 3 → 2。
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        await PowerCmd.Apply<RegenPower>(
            choiceContext, Owner.Creature, 2m, Owner.Creature, this);
        await PowerCmd.Apply<PlatingPower>(
            choiceContext, Owner.Creature, 2m, Owner.Creature, this);
    }

    /// <summary>「光环普照」：真实触发时队友也获得 2 层再生 + 2 层覆甲。</summary>
    public override async Task TriggerAuraOnAllies(PlayerChoiceContext choiceContext)
    {
        foreach (Creature ally in AlliedPlayers)
        {
            await PowerCmd.Apply<RegenPower>(
                choiceContext, ally, 2m, Owner.Creature, this);
            await PowerCmd.Apply<PlatingPower>(
                choiceContext, ally, 2m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Ethereal);
}
