using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace TrainerMod.Content.Powers;

public abstract class FormationPower : TrainerPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool ShouldPlayVfx => false;
    protected override bool IsVisibleInternal => true;
    internal abstract int Rank { get; }
    internal bool Enhanced { get; private set; }
    protected override string SmartDescriptionLocKey =>
        Id.Entry + (Enhanced ? ".enhanced.description" : ".smartDescription");

    internal virtual int StartingMaxHp => 0;
    internal virtual int StartingInstinct => 0;
    internal virtual int StartingStrength => 0;

    internal static async Task<FormationPower?> Assign(PlayerChoiceContext ctx, Creature pet,
        BeastCommandPower command, int rank, bool enhanced)
    {
        if (command.Rank != 0 || pet.PetOwner is not { } player) return null;
        FormationPower? position = rank switch
        {
            1 => await PowerCmd.Apply<FrontRankPower>(ctx, pet, 1, player.Creature, null),
            2 => await PowerCmd.Apply<MiddleRankPower>(ctx, pet, 1, player.Creature, null),
            3 => await PowerCmd.Apply<BackRankPower>(ctx, pet, 1, player.Creature, null),
            _ => throw new ArgumentOutOfRangeException(nameof(rank))
        };
        return position != null && position.Bind(command, enhanced) ? position : null;
    }

    internal bool Bind(BeastCommandPower command, bool enhanced)
    {
        if (command.Rank != 0 || command.Owner != Owner) return false;
        Enhanced = enhanced;
        command.AssignRank(this);
        return true;
    }
}

public sealed class FrontRankPower : FormationPower
{
    internal override int Rank => 1;
    internal override int StartingMaxHp => Enhanced ? 6 : 0;

    public override Creature ModifyUnblockedDamageTarget(Creature target, decimal amount,
        ValueProp props, Creature? dealer) =>
        target == Owner.PetOwner?.Creature && Owner.IsAlive && props.IsPoweredAttack() ? Owner : target;
}

public sealed class MiddleRankPower : FormationPower
{
    internal override int Rank => 2;
    internal override int StartingInstinct => Enhanced ? 4 : 2;
}

public sealed class BackRankPower : FormationPower
{
    internal override int Rank => 3;
    internal override int StartingStrength => Enhanced ? 2 : 1;
}
