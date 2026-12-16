using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 舍己为人（Selfless）的层数载体：**每当你失去生命值**，所有盟友（其他玩家）获得等同于层数的格挡。
///
/// 判据与十字吊坠的"失去生命值"一致：`AfterCurrentHpChanged` 且 delta &lt; 0（每次掉血事件算一次，
/// 不按掉血量）。格挡是 power 来源：`ValueProp.Unpowered`、不传 CardPlay。
/// </summary>
public sealed class SelflessPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (Owner is not { } owner || creature != owner) return;
        if (delta >= 0) return;
        if (!CombatManager.Instance.IsInProgress) return;
        if (owner.CombatState is not { } combatState) return;

        List<Creature> allies = combatState.PlayerCreatures
            .Where(c => c.IsAlive && c.IsPlayer && c != owner)
            .ToList();
        if (allies.Count == 0) return;

        Flash();
        foreach (Creature ally in allies)
        {
            await CreatureCmd.GainBlock(ally, Amount, ValueProp.Unpowered, null);
        }
    }
}
