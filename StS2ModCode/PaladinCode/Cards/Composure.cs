using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 沉稳（Composure）——罕见技能：0 费。
/// 在本回合保留你的手牌（复用本体的 <see cref="RetainHandPower"/>，
/// 在玩家回合结束时递减）。升级后这张牌自身获得「保留」。
/// </summary>
public sealed class Composure : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public Composure()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RetainHandPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
