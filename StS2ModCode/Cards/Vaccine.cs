using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 疫苗（Vaccine）——2（1）费能力，稀有卡。
/// 每当自身获得疫病时，转而获得 1 点力量和敏捷（疫病本身被完全取代）。
/// </summary>
public sealed class Vaccine : StS2Card
{
    private const string _statKey = "Stats";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_statKey, 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public Vaccine()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<VaccinePower>(choiceContext, Owner.Creature, DynamicVars[_statKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 2→1（力敏固定 1）。
        EnergyCost.UpgradeBy(-1);
    }
}
