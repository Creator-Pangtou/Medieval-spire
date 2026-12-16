using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 迷失信仰（Lost Faith）——罕见技能：0 费。
/// 反转你的荣耀层数（正值变负、负值变正），抽 2（3）张牌。**虚无是常驻关键词**（设计稿无括号）。
///
/// 反转走 <see cref="GloryHelper.AddAsync"/>（delta = -2×当前层数），
/// 因此照常受上下限约束——按荣耀现有规则结算。
/// 升级只加抽牌数（2→3），不再给「保留」。
/// </summary>
public sealed class LostFaith : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public LostFaith()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int current = owner.Creature.GetPower<GloryPower>()?.Amount ?? 0;
        if (current != 0)
        {
            await GloryHelper.AddAsync(
                choiceContext, owner.Creature, -2 * current, owner.Creature, this);
        }

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
