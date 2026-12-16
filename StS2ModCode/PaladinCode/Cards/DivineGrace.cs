using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神恩术（Divine Grace）——罕见技能：0 费，虚无、消耗。
/// 荣耀为负时，回复等量生命值；荣耀为正时，抽等量牌。升级后去掉虚无。
///
/// 荣耀读 <see cref="GloryPower"/> 的当前层数（正负都是它）；0 层时什么都不做。
/// 回复/抽牌数量 = |荣耀|，抽牌走正常抽牌管线（会触发"抽到时"的效果）。
/// </summary>
public sealed class DivineGrace : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Glory)
    ];

    public DivineGrace()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal glory = Owner.Creature.GetPower<GloryPower>()?.Amount ?? 0m;

        if (glory < 0m)
        {
            await CreatureCmd.Heal(Owner.Creature, -glory);
        }
        else if (glory > 0m)
        {
            await CardPileCmd.Draw(choiceContext, glory, Owner);
        }
    }

    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Ethereal);
}
