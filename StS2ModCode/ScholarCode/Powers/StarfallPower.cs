using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Vfx;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 陨星术的延迟伤害：**接下来的 N 个回合开始时，对所有敌人造成一次固定伤害**
/// （N = 层数 = 打出时算出的 2 + 智慧；伤害由 `SetDamage` 存进来——Amount 被回合数占用，
/// 照本体「炸弹」/「坚韧之环」的做法）。
///
/// · `Instanced`：每张陨星术一个实例，各算各的回合数/伤害；
/// · 触发在 `AfterPlayerTurnStart`（自己的回合开始），打一发后 `Decrement`，
///   层数归零时引擎自动移除；
/// · 伤害按打出那一刻的数值固定（`Unpowered`）：**力量/精进等不看目标的加成在打出时
///   已算进 `SetDamage`**（作者口径「就像坚韧之环吃敏捷」），之后不再重算、也不再吃易伤。
/// </summary>
public sealed class StarfallPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(0m, ValueProp.Unpowered)
    ];

    /// <summary>设定这一发陨星的伤害（Amount 留给回合数，伤害另存）。</summary>
    public void SetDamage(decimal damage)
    {
        AssertMutable();
        DynamicVars.Damage.BaseValue = damage;
    }

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;
        if (Owner.IsDead || Owner.CombatState is not { } state) return;
        if (Amount <= 0) return;

        Flash();
        await StarfallVfx.RainAsync(state.HittableEnemies);
        await CreatureCmd.Damage(choiceContext, state.HittableEnemies, DynamicVars.Damage, Owner);
        await PowerCmd.Decrement(this);
    }
}
