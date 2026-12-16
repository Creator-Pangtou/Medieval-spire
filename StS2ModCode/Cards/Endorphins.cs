using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 内啡肽（Endorphins）——1（0）费能力，稀有卡。
/// 你打出的带有**熟练**的牌会洗入抽牌堆（而不是进弃牌堆）。
/// </summary>
public sealed class Endorphins : StS2Card
{
    public Endorphins()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>描述里金标了「熟练」——补关键词悬停说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PlagueDoctorKeywords.Mastery)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<EndorphinsPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0。
        EnergyCost.UpgradeBy(-1);
    }
}
