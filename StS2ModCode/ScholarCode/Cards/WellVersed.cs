using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 博览群书（Well-Versed）——罕见能力：1（0）费。
/// **每回合你的手牌首次大于等于 10 张时，获得 e。**（可叠加：N 层 = N 点能量）
///
/// 触发点是 WellVersedPower：手牌进牌（AfterCardChangedPiles）与回合开始
/// （AfterPlayerTurnStart，抽牌之后）各查一次，每回合只触发一次
/// （用回合号记账，所以"上回合保留 10 张"在下回合开始会直接触发）。
/// </summary>
public sealed class WellVersed : ScholarCard
{
    public WellVersed()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<WellVersedPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
