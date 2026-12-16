using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 大瓶药剂（Potion Bottle）——3 费技能，普通卡。
/// 给予目标 16（20）层疫病。熟练：本卡牌费用 -1（本场战斗永久）。
/// </summary>
public sealed class PotionBottle : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlaguePower>(16m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public PotionBottle()
        : base(3, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        await PowerCmd.Apply<PlaguePower>(choiceContext, target, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);

        //熟练：本场战斗费用 -1（精益求精则多触发一次）。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            EnergyCost.AddThisCombat(-1);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：疫病 16→20（费用固定 3）。
        DynamicVars["PlaguePower"].UpgradeValueBy(4m);
    }
}