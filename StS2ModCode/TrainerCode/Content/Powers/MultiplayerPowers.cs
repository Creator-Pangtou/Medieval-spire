using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Keywords;

namespace TrainerMod.Content.Powers;

public sealed class SharedHarvestTrainerPower : LegionPower
{
    private const int Interval = 3;
    private sealed class Data
    {
        public int Remaining = Interval;
    }

    // 和环绕轨道一样，每次施加独立倒计数，Amount 只表示单次收益。
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    protected override object InitInternalData() => new Data();
    public override int DisplayAmount => GetInternalData<Data>().Remaining;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(TrainerKeywords.Trigger), HoverTipFactory.Static(StaticHoverTip.Block)];

    internal async Task CountTriggerAsync()
    {
        if (Owner.IsDead || Owner.CombatState is not { } combat) return;
        var data = GetInternalData<Data>();
        bool grant = --data.Remaining == 0;
        // 先复位，避免获得格挡引发新的触发时重复结算。
        if (grant) data.Remaining = Interval;
        InvokeDisplayAmountChanged();
        if (!grant) return;

        Flash();
        foreach (var player in combat.PlayerCreatures)
            if (player.IsAlive)
                await CreatureCmd.GainBlock(player, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class ScarsTrainerPower : LegionPower
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (delta >= 0 || !creature.IsPlayer || Owner.IsDead || Owner.CombatState is not { } combat
            || creature.CombatState != combat) return;

        var players = combat.PlayerCreatures.Where(c => c.IsAlive).ToList();
        if (players.Count == 0) return;
        if (Owner.Player!.RunState.Rng.CombatTargets.NextItem(players) is not { } target) return;
        Flash();
        await PowerCmd.Apply<StrengthPower>(new BlockingPlayerChoiceContext(), target, Amount, Owner, null);
    }
}
