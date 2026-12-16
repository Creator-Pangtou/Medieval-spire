using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 勇往直前（Press Forward）——罕见能力：1 费。
/// 在你的回合开始时，失去 2 点生命值，额外抽 1 张牌；可叠加（每层各自累加）。
/// 升级获得固有。
/// </summary>
public sealed class PressForward : PaladinCard
{
    public PressForward()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PressForwardPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);
}
