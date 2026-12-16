using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 兴奋剂（Stimulant）——0 费技能，普通卡。
/// 获得 2（3）点能量。熟练：本卡牌费用 +1（本场战斗永久）。
/// </summary>
public sealed class Stimulant : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public Stimulant()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);

        //熟练：本场战斗费用 +1（精益求精则多触发一次）。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            EnergyCost.AddThisCombat(1);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：能量 2→3。
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}