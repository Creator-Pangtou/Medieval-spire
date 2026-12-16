using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神圣之躯（Divine Body）——最终奖励能力牌：0 费，
/// 荣耀上限 +2、获得 3 点韧性、获得 3 层荣耀。
/// 升级后获得「固有」（设计稿的 `（固有）`）。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class DivineBody : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GloryTip,
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    public override bool CanBeGeneratedInCombat => false;

    public DivineBody()
        : base(0, CardType.Power, CardRarity.Quest, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        GloryHelper.AddCap(Owner.Creature, 2);
        await PowerCmd.Apply<TenacityPower>(
            choiceContext, Owner.Creature, 3m, Owner.Creature, this);
        await GloryHelper.AddAsync(choiceContext, Owner.Creature, 3, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
