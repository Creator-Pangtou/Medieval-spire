using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Powers;
using TrainerMod.Keywords;

namespace TrainerMod.Content.Relics;

public abstract class CountingTrainerRelic : TrainerIconRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;
    protected abstract int Threshold { get; }
    public override bool ShowCounter => true;
    public override int DisplayAmount => Progress;

    private int progress;
    [SavedProperty]
    public int Progress
    {
        get => progress;
        set
        {
            AssertMutable();
            progress = value;
            Status = value == Threshold - 1 ? RelicStatus.Active : RelicStatus.Normal;
            InvokeDisplayAmountChanged();
        }
    }

    // Reset before resolving the effect: a triggered effect can cause another event.
    internal bool Advance()
    {
        Progress = (Progress + 1) % Threshold;
        return Progress == 0;
    }
}

[Pool(typeof(TrainerRelicPool))]
public sealed class EyePatchTrainer : CountingTrainerRelic
{
    protected override string IconBaseName => "eye_patch_trainer";
    protected override int Threshold => 10;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Beasts, TrainerHoverTips.Command, HoverTipFactory.Static(StaticHoverTip.Block)];

    internal async Task AfterAction()
    {
        if (!Advance() || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, 8, ValueProp.Unpowered, null);
    }
}

[Pool(typeof(TrainerRelicPool))]
public sealed class SpearTrainer : CountingTrainerRelic
{
    protected override string IconBaseName => "spear_trainer";
    protected override int Threshold => 3;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];

    internal async Task AfterTrigger(PlayerChoiceContext ctx)
    {
        if (!Advance() || !Owner.Creature.IsAlive || Owner.Creature.CombatState is not { } combat ||
            CombatManager.Instance.IsOverOrEnding) return;
        var enemies = combat.HittableEnemies.Where(c => c.IsAlive).ToList();
        if (enemies.Count == 0 || Owner.RunState.Rng.CombatTargets.NextItem(enemies) is not { } enemy) return;
        Flash();
        await CreatureCmd.Damage(ctx, enemy, 6, ValueProp.Unblockable | ValueProp.Unpowered, Owner.Creature, null, null);
    }
}

[Pool(typeof(TrainerRelicPool))]
public sealed class BaitTrainer : TrainerIconRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;
    protected override string IconBaseName => "bait_trainer";
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger)];

    // BeforeCombatStartLate refreshes the listener list, including the new discard pile cards.
    public override Task BeforeCombatStart()
    {
        Flash();
        return SetTrapsTrainerPower.AddTraps(Owner, 2);
    }
}
