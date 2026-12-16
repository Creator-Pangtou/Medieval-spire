using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 堕落之魂（Fallen Soul）——最终奖励能力牌：0 费，
/// 荣耀下限 -7、获得 3 点力量、失去 5 层荣耀。
/// 升级后获得「固有」（设计稿的 `（固有）`）。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class FallenSoul : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GloryTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override bool CanBeGeneratedInCombat => false;

    public FallenSoul()
        : base(0, CardType.Power, CardRarity.Quest, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        GloryHelper.AddFloor(Owner.Creature, 7);
        await PowerCmd.Apply<StrengthPower>(
            choiceContext, Owner.Creature, 3m, Owner.Creature, this);
        await GloryHelper.AddAsync(choiceContext, Owner.Creature, -5, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
