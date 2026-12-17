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
/// 轻甲（Light Armor）——稀有技能：1 费。
/// 抽 3（4）张牌；你的下两个回合开始时格挡不会消失。
///
/// "格挡不消失"直接用本体「残影」<see cref="BlurPower"/>（Counters：由它拦下
/// `ShouldClearBlock`，并在你的每个回合开始时自减一层），和原版 BLUR 卡同口径。
/// </summary>
public sealed class LightArmor : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    public LightArmor()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 先抽牌，再挂残影（按设计稿顺序）。
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        await PowerCmd.Apply<BlurPower>(
            choiceContext, Owner.Creature, 2m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
