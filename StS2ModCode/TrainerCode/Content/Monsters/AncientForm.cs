using MedievalSpire.CardEffects.Trainer;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Powers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using TrainerMod.Systems;
using TrainerMod.UI;

namespace TrainerMod.Content.Monsters;

// Keep the combat creature and its powers intact. This is neither a death nor a new recruitment.
internal sealed record AncientForm(string Id, BeastAnchor Anchor, float Scale, float Width, float Height,
    int Health, System.Func<AncientBeastPower> Trait)
{
    private static readonly AncientForm[] Forms =
    [
        new("allosaurus", BeastAnchor.Ground, .26f, 304, 200, 18, () => ModelDb.Power<AllosaurusPower>()),
        new("pteranodon", BeastAnchor.Overhead, .26f, 280, 182, 15, () => ModelDb.Power<PteranodonPower>()),
        // Size the foot, not the entire leg. Only the lower part is selectable.
        new("diplodocus", BeastAnchor.Ground, .46f, 298, 300, 30, () => ModelDb.Power<DiplodocusPower>())
    ];

    internal static System.Collections.Generic.IReadOnlyList<AncientForm> All { get; } = System.Array.AsReadOnly(Forms);

    internal static Creature? Front(Player owner) => BeastCommands.GetBeasts(owner)
        .Where(c => c.Monster is BeastModel)
        .OrderBy(c => BeastCommands.GetCommandPower(c)?.Rank is > 0 and var rank ? rank : int.MaxValue)
        .FirstOrDefault();

    internal int ReplacementHealth(BeastModel model, Creature pet)
    {
        // Preserve the bonus, not the old base HP. Repeated transformations must not compound it.
        int previous = model.Ancient?.Health ?? model.MaxInitialHp;
        if (BeastCommands.GetCommandPower(pet) is ExperimentStagePower { Stage: > 1 } stage &&
            pet.MaxHp == ExperimentModel.BaseHealth + stage.Stage - 1)
            previous = pet.MaxHp;
        return Health + System.Math.Max(0, pet.MaxHp - previous);
    }

    internal static async Task Transform(PlayerChoiceContext ctx, Player owner)
    {
        if (Front(owner) is not { Monster: BeastModel model } pet) return;
        var form = owner.RunState.Rng.CombatCardGeneration.NextItem(Forms);
        if (form == null) return;
        int hp = form.ReplacementHealth(model, pet);
        if (model.AncientTrait is { } old && pet.Powers.Contains(old) && model.Ancient != form)
            await PowerCmd.Remove(old);
        var shift = TestMode.IsOn ? null : AncientShift.Capture(pet);
        model.Ancient = form;
        await CreatureCmd.SetMaxAndCurrentHp(pet, hp);
        var trait = form.Trait();
        if (!pet.HasPower(trait.Id))
        {
            var applied = (AncientBeastPower)trait.ToMutable();
            await PowerCmd.Apply(ctx, applied, pet, 1, owner.Creature, null, silent: true);
            model.AncientTrait = applied;
        }
        BeastLayout.LockFormation(owner);
        if (!TestMode.IsOn)
            foreach (var ally in BeastCommands.GetBeasts(owner))
                BeastLayout.ArrangeOne(ally);
        shift?.Reveal(form.Id);
    }

    internal void Bind(NCreature node, bool restart = false)
    {
        var visuals = node.Visuals;
        if (visuals.GetNodeOrNull<Node2D>("%Visuals") is not { } sprite || !sprite.IsClass("SpineSprite")) return;
        if (!restart && sprite.GetMeta("ancient_form", "").AsString() == Id) return;
        var data = CombatVisuals.Skeleton(Id);
        visuals.Scale = Vector2.One;
        sprite.Call("set_skeleton_data_res", data);
        sprite.Scale = Vector2.One * Scale;
        sprite.Position = Vector2.Zero;
        sprite.Call("get_animation_state").AsGodotObject()?.Call("set_animation", "idle_loop", true, 0);
        var bounds = visuals.Bounds;
        bounds.Position = new Vector2(-Width / 2, -Height);
        bounds.Size = new Vector2(Width, Height);
        visuals.GetNode<Marker2D>("%CenterPos").Position = new Vector2(0, -Height / 2);
        visuals.GetNode<Marker2D>("%IntentPos").Position = new Vector2(0, -Height - 66);
        visuals.GetNode<Marker2D>("%TalkPos").Position = new Vector2(Width / 3, -Height * .85f);
        node.UpdateBounds(visuals);
        sprite.SetMeta("ancient_form", Id);
    }
}
