using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 天神形态（Divine Form）——稀有能力：3 费。
/// 你每回合的前 1 张攻击牌造成伤害时，获得等量格挡；可叠加（2 张 = 前 2 张）。
/// 升级后获得保留。
///
/// 伤害口径照本体「拳斗」：`TotalDamage + OverkillDamage`（含被格挡与过量部分）。
/// 每回合按**攻击牌实例**计数，多段攻击的每一段都算进同一张牌的格挡合计。
/// </summary>
public sealed class DivineForm : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public DivineForm()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DivineFormPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
