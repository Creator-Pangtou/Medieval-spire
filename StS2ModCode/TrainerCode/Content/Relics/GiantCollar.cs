using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Systems;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;

namespace TrainerMod.Content.Relics;

[Pool(typeof(TrainerRelicPool))]
public sealed class GiantCollar : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    private const string RelicDir = Trainer.ResourceRoot + "/images/relics/";
    protected override string IconBaseName => "giant_collar";
    public override string PackedIconPath => RelicDir + IconBaseName + ".png";
    protected override string PackedIconOutlinePath => RelicDir + IconBaseName + "_outline.png";
    protected override string BigIconPath => RelicDir + "big/" + IconBaseName + ".png";

    internal bool Matches(Creature creature) =>
        creature.PetOwner == Owner && BeastCommands.GetCommandPower(creature)?.HasRank(1) == true;

    internal async Task HandleDeathHook(PlayerChoiceContext ctx, Creature creature, bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented || !Matches(creature)
            || Owner.Creature.CombatState is not { } combat) return;
        Flash();
        await StS2Mod.StS2ModCode.Compat.EngineCompat.DamageAsync(ctx, combat.HittableEnemies, creature.MaxHp, ValueProp.Unpowered, Owner.Creature, null, null);
    }
}
