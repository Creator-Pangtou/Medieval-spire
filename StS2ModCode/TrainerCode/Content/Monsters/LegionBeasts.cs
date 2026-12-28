using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Piles;
using TrainerMod.UI;

namespace TrainerMod.Content.Monsters;

public abstract class LegionBeast(int hp, float size, BeastAnchor anchor = BeastAnchor.Ground) : BeastModel(hp, anchor)
{
    public override string? CustomVisualPath => SceneHelper.GetScenePath("creature_visuals/osty");
    public override float VisualScale => size;
    public override MegaCrit.Sts2.Core.Nodes.Combat.NCreatureVisuals? CreateCustomVisuals() => this switch
    {
        StitchedModel => CombatVisuals.Create("stitched", .119f, 180, 164),
        RabbitModel => CombatVisuals.Create("rabbit", .192f, 153, 105),
        FoxModel => CombatVisuals.Create("fox", .174f, 298, 144),
        LionModel => CombatVisuals.Create("lion", .154f, 196, 153),
        ElephantModel => CombatVisuals.Create("elephant", .129f, 284, 188),
        VultureModel => CombatVisuals.Create("vulture", .155f, 191, 170),
        BoarModel => CombatVisuals.Create("boar", .165f, 232, 152),
        RatModel => CombatVisuals.Create("rat", .172f, 236, 123),
        TurtleModel => CombatVisuals.Create("turtle", .175f, 246, 157),
        _ => null
    };
    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        string dead = "die";
        if (controller.HasAnimation("idle_loop") && controller.HasAnimation("death")) dead = "death";
        return SetupAnimationState(controller, "idle_loop", dead, false, "hurt", false, "attack", false, "cast", false);
    }

}

public sealed class VultureModel() : LegionBeast(10, 1f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<VultureCommandPower>().ToMutable();
}

public sealed class BoarModel() : LegionBeast(12, 1f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<BoarCommandPower>().ToMutable();
}

public sealed class RatModel() : LegionBeast(8, 0.52f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<RatCommandPower>().ToMutable();
}

public sealed class TurtleModel() : LegionBeast(15, 0.8f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<TurtleCommandPower>().ToMutable();

}

public sealed class RabbitModel() : LegionBeast(8, 0.62f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<RabbitCommandPower>().ToMutable();
}

public sealed class StitchedModel() : LegionBeast(15, 0.93f, BeastAnchor.Overhead)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<StitchedCommandPower>().ToMutable();
    internal static async Task ChangeCommand(Player player, Creature beast)
    {
        if (beast.PetOwner != player || BeastCommands.GetCommandPower(beast) is not { } power || CommandPile.Resolve(player) == null) return;
        for (int i = 0; i < power.SlotCount; i++)
        {
            if (power.Peek(i)?.LiveCard is not TrainerCommandCard old ||
                LegionEffects.RandomCommand(player, old.Id) is not { } next) continue;
            var previous = power.Take(i);
            power.Set(i, new BeastCommandPower.Slot { LiveCard = next, CardId = next.Id });
            var moved = await CardPileCmd.Add(next, CommandPile.CommandPileType, CardPilePosition.Top, null, false);
            if (moved.success) await CardPileCmd.RemoveFromCombat(old, true);
            else power.Set(i, previous);
        }
        CommandSlotBar.Refresh(beast);
    }
}

public sealed class FoxModel() : LegionBeast(10, 0.72f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<FoxCommandPower>().ToMutable();

}

public sealed class LionModel() : LegionBeast(15, 1.12f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<LionCommandPower>().ToMutable();

}

public sealed class ElephantModel() : LegionBeast(20, 1.25f)
{
    public override PowerModel CreateCommandPower() => ModelDb.Power<ElephantCommandPower>().ToMutable();

}
