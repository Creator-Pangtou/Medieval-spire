using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Content.Relics;
using TrainerMod.Systems;

namespace TrainerMod.Content.Potions;

public abstract class TrainerPotion(string icon) : CustomPotionModel
{
    public override TargetType TargetType => TargetType.Self;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    private const string Root = Trainer.ResourceRoot + "/images/potions/";
    public override string CustomPackedImagePath => Root + icon + ".png";
    public override string CustomPackedOutlinePath => Root + icon + "_outline.png";
    public override string CustomLargeImagePath => Root + "large/" + icon + ".png";
}

[Pool(typeof(TrainerPotionPool))]
public sealed class CommandPotion() : TrainerPotion("command_potion")
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Command];

    protected override async Task OnUse(PlayerChoiceContext ctx, Creature? target)
    {
        if (LegionEffects.RandomCommand(Owner) is not { } card) return;
        card.MakeFreeOnceThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }
}

[Pool(typeof(TrainerPotionPool))]
public sealed class InstinctPotion() : TrainerPotion("instinct_potion")
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Instinct", 3)];
    public override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts, TrainerHoverTips.Instinct];
    public override bool PassesCustomUsabilityCheck => !IsMutable || Owner == null || BeastCommands.GetBeasts(Owner).Count > 0;

    protected override Task OnUse(PlayerChoiceContext ctx, Creature? target) =>
        InstinctEngine.Grant(ctx, Owner, _ => DynamicVars["Instinct"].IntValue);
}

[Pool(typeof(TrainerPotionPool))]
public sealed class LargeFruitJuice() : TrainerPotion("large_fruit_juice")
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.AnyTime;
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(4)];
    public override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Beasts];

    internal static (int Bit, Creature? Pet) Resolve(BoneWhistle roster, IReadOnlyList<Creature>? active)
    {
        // Rank is the original formation slot, unlike the front effect inherited by a vulture.
        int bit = roster.OrderedTeam().FirstOrDefault();
        var front = active?.FirstOrDefault(c => c.IsAlive && c.Monster is BeastModel &&
            BeastCommands.GetCommandPower(c)?.Rank == 1);
        return (bit, front);
    }

    private (BoneWhistle? Roster, int Bit, Creature? Pet) Recipient()
    {
        if (Owner.Relics.OfType<BoneWhistle>().FirstOrDefault() is not { } roster) return default;
        var (bit, pet) = Resolve(roster, CombatManager.Instance.IsInProgress ? BeastCommands.GetBeasts(Owner) : null);
        return (roster, bit, pet);
    }

    public override bool PassesCustomUsabilityCheck => !IsMutable || Owner == null || Recipient().Bit != 0;

    protected override async Task OnUse(PlayerChoiceContext ctx, Creature? target)
    {
        var (roster, bit, pet) = Recipient();
        if (roster == null || bit == 0) return;
        int amount = DynamicVars.MaxHp.IntValue;
        roster.AddJuice(bit, amount);
        if (pet != null && BeastCommands.GetCommandPower(pet) is not ExperimentStagePower { Stage: > 1 })
            await CreatureCmd.GainMaxHp(pet, amount);
    }
}
