using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 附加法球（Bound Orb）——罕见能力，**法术**：2 费。
/// **每打出一张法术牌，对随机敌人造成 6（8）+智慧 点伤害。**
///
/// 这张牌本身是法术，所以打出后立刻触发一次自己的 power（设计稿明确口径）。
/// 伤害在 <see cref="SpellOrbPower"/> 里用 `ValueProp.Unpowered` 结算，不吃力量。
/// </summary>
public sealed class BoundOrb : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("DamageBase", 6m),
        new WisdomScaledVar("CalculatedDamage", "DamageBase").WithMultiplier(WisdomMultiplier)
    ];

    public BoundOrb()
        : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        decimal damage = ((CalculatedVar)DynamicVars["CalculatedDamage"]).Calculate(null);
        if (damage <= 0m) return;

        await PowerCmd.Apply<SpellOrbPower>(
            choiceContext, owner.Creature, damage, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["DamageBase"].UpgradeValueBy(2m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
