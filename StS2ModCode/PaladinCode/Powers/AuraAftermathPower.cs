using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 光环余波的状态载体（可见，Counter，可叠加）。
///
/// **层数 = 累积的每次触发数值**：打一张未升级的光环余波 +2，升级版 +3，
/// 多张相加；每次**触发**光环时按当前层数结算一次
/// —— 获得等量格挡、对所有敌人造成等量伤害（"打出光环"本身不再触发）。
/// （与「军饷」同一套"层数直接当数值"的记账法，天然可叠加。）
///
/// **数值口径是"power 类型"**（照本体 power 的惯例，两者都走 `ValueProp.Unpowered`）：
///   · 格挡不吃荣耀/敏捷（不是卡牌来源，也不计入 `AuraBlockDepth`）；
///   · 伤害不吃力量/易伤/荣耀，也不触发荆棘（Unpowered 不算 powered attack）；
///   · cardSource 传 null：不是任何一张牌打出的伤害，不占用「天神形态」等按牌记账的效果。
/// </summary>
public sealed class AuraAftermathPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>触发一个光环后结算一次（层数就是格挡/伤害数值）。</summary>
    public async Task TriggerAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || Amount <= 0) return;
        if (owner.CombatState is not { } combatState) return;

        Flash();

        // power 类型：Unpowered，不吃任何卡牌来源的加成（荣耀/敏捷/力量/易伤）。
        await CreatureCmd.GainBlock(owner, Amount, ValueProp.Unpowered, null);

        List<Creature> enemies = combatState.HittableEnemies
            .Where(enemy => enemy.IsAlive)
            .ToList();
        if (enemies.Count == 0) return;

        await EngineCompat.DamageAsync(choiceContext, enemies, Amount, ValueProp.Unpowered, owner, null, null);
    }

    /// <summary>光环系统统一入口：找出该玩家身上的光环余波并结算。</summary>
    public static async Task NotifyAsync(PlayerChoiceContext choiceContext, Player? owner)
    {
        if (owner?.Creature is not { } creature) return;
        if (creature.GetPower<AuraAftermathPower>() is not { } power) return;

        await power.TriggerAsync(choiceContext);
    }
}
