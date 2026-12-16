using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 尖刺铠甲（Spiked Armor）——2 费罕见能力：
/// 获得 7（9）层荆棘；每次实际失去生命值时，按「尖刺铠甲」power 层数失去等量荆棘。
///
/// power 可见且可叠加：每打出一次叠 1 层，叠 N 层就每次掉血扣 N 层。
/// 荆棘归零后 power 仍保留（作者要求），之后重新获得荆棘仍会按层数扣。
/// </summary>
public sealed class SpikedArmor : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ThornsPower>(7m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>()
    ];

    public SpikedArmor()
        : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ThornsPower>(
            choiceContext, Owner.Creature, DynamicVars["ThornsPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<SpikedArmorPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["ThornsPower"].UpgradeValueBy(2m);
}
