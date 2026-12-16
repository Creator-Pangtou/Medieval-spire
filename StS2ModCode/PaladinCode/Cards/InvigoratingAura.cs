using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 振奋光环（Invigorating Aura）——普通技能：1（0）费，光环。
/// 稀有度与「虚弱光环」互换（罕见 → 普通）。
/// 光环效果：获得 1 点能量。升级只减费用。
/// </summary>
public sealed class InvigoratingAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    public InvigoratingAura()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override Task TriggerAura(PlayerChoiceContext choiceContext)
        => PlayerCmd.GainEnergy(1m, Owner);

    /// <summary>「光环普照」：真实触发时队友也各获得 1 点能量。</summary>
    public override async Task TriggerAuraOnAllies(PlayerChoiceContext choiceContext)
    {
        foreach (Creature ally in AlliedPlayers)
        {
            if (ally.Player is { } allyPlayer)
            {
                await PlayerCmd.GainEnergy(1m, allyPlayer);
            }
        }
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
