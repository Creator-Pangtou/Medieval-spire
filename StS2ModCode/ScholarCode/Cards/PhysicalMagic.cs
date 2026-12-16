using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 物理魔法（Physical Magic）——罕见能力：1 费。
/// **获得 20 层枯竭。获得 4（6）点力量。**
///
/// 枯竭固定 20 层；力量 4→6（升级 +2）。
/// 不是法术，所以不会被自己刚上的枯竭锁住。
/// </summary>
public sealed class PhysicalMagic : ScholarCard
{
    private const decimal DepletionAmount = 20m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Strength", 4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Depletion),
            HoverTipFactory.FromPower<StrengthPower>()
        ]);

    public PhysicalMagic()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<DepletionPower>(
            choiceContext, owner.Creature, DepletionAmount, owner.Creature, this);

        await PowerCmd.Apply<StrengthPower>(
            choiceContext, owner.Creature, DynamicVars["Strength"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Strength"].UpgradeValueBy(2m);
}
