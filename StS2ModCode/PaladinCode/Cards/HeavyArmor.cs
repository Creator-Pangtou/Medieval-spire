using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 重铠加身（Heavy Armor）——稀有技能：0 费，消耗。
/// 获得 11（14）层覆甲；在你接下来的 3 回合内无法再从卡牌中获得格挡。
///
/// 禁格挡部分直接复用本体「应急按钮」（PanicButton）的 <see cref="NoBlockPower"/>：
/// 它在目标拥有者的回合结束（敌方侧回合末）递减，`ModifyBlockMultiplicative`
/// 只拦 `cardSource != null` 的卡牌格挡，不拦覆甲/遗物等来源。
/// </summary>
public sealed class HeavyArmor : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlatingPower>(11m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public HeavyArmor()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(
            choiceContext, Owner.Creature, DynamicVars["PlatingPower"].BaseValue, Owner.Creature, this);

        await PowerCmd.Apply<NoBlockPower>(
            choiceContext, Owner.Creature, 3m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["PlatingPower"].UpgradeValueBy(3m);
}
