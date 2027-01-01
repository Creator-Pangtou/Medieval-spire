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
/// 收集组织（Tissue Collection）——2 费能力，稀有卡。
/// 每当一个敌人死于疫病，获得 2（3）点最大生命值。
/// </summary>
public sealed class TissueCollection : StS2Card
{
    public override bool CanBeGeneratedInCombat => false;

    private const string _hpKey = "Hp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_hpKey, 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public TissueCollection()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<TissueCollectionPower>(choiceContext, Owner.Creature, DynamicVars[_hpKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：最大生命 2→3。
        DynamicVars[_hpKey].UpgradeValueBy(1m);
    }
}
