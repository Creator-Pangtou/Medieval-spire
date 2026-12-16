using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 雄心（Ambition）的叠层载体：每打出一张雄心叠 5 层（Counter）。
/// 自己回合开始时，对所有敌人造成「当前回合数 × 层数」点伤害。
///
/// 伤害按 **power 口径** 结算：`ValueProp.Unpowered`、无 cardSource——
/// 不吃荣耀/力量/易伤/敏捷，也不触发荆棘（与「光环余波」同口径）。
/// 回合数取 <c>PlayerCombatState.TurnNumber</c>（本场第几回合，从 1 起）。
/// </summary>
public sealed class AmbitionPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || player.PlayerCombatState is not { } state) return;
        if (!CombatManager.Instance.IsInProgress) return;

        List<Creature> enemies = Owner.CombatState?.HittableEnemies
            .Where(enemy => enemy.IsAlive)
            .ToList() ?? [];
        if (enemies.Count == 0) return;

        Flash();

        decimal amount = Amount * state.TurnNumber;
        await EngineCompat.DamageAsync(choiceContext, enemies, amount, ValueProp.Unpowered, Owner, null, null);
    }
}
