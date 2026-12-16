using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 禁忌知识（Forbidden Knowledge）——罕见技能：0 费，抽 2（3）张牌；
/// **下回合开始时少抽 1 张牌**（可叠加，代价由 <see cref="ReduceHandDrawPower"/> 承载）。
/// </summary>
public sealed class ForbiddenKnowledge : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public ForbiddenKnowledge()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int draw = DynamicVars.Cards.IntValue;
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }

        await PowerCmd.Apply<ReduceHandDrawPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
