using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using TrainerMod.Content.Cards;

namespace TrainerMod.Content.Relics;

public abstract class TrainerIconRelic : CustomRelicModel
{
    private const string RelicDir = Trainer.ResourceRoot + "/images/relics/";
    public override string PackedIconPath => RelicDir + IconBaseName + ".png";
    protected override string PackedIconOutlinePath => RelicDir + IconBaseName + "_outline.png";
    protected override string BigIconPath => RelicDir + "big/" + IconBaseName + ".png";
}

[Pool(typeof(TrainerRelicPool))]
public sealed class SilverBellTrainer : TrainerIconRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override string IconBaseName => "silver_bell_trainer";
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Beasts, HoverTipFactory.FromPower<StrengthPower>(), HoverTipFactory.FromPower<DexterityPower>()];
}

[Pool(typeof(TrainerRelicPool))]
public sealed class TinderTrainer : TrainerIconRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override string IconBaseName => "tinder_trainer";
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<LandMineTrainer>(false);
    public override Task BeforeCombatStartLate() => MinefieldTrainer.GiveMines(Owner, Owner, 1, false);
}

[Pool(typeof(TrainerRelicPool))]
public sealed class HoneydewTrainer : TrainerIconRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override string IconBaseName => "honeydew_trainer";
    public override bool HasUponPickupEffect => true;
    [SavedProperty] public int BeastBit { get; set; }
    public override Task AfterObtained()
    {
        BeastBit = Owner.Relics.OfType<BoneWhistle>().FirstOrDefault()?.OrderedTeam().FirstOrDefault() ?? 0;
        return Task.CompletedTask;
    }

    internal int Bonus(int bit) => BeastBit != 0 && BeastBit == bit ? 6 : 0;
    internal static int BonusFor(Player player, BeastChoice choice) =>
        player.Relics.OfType<HoneydewTrainer>().Sum(melon => melon.Bonus(choice.Bit));
}
