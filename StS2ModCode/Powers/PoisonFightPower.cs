using System;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 以毒攻毒（Poison Fight）的 power：**每当你获得减益时，给予所有敌人同等减益**。
/// **可叠加**：层数即倍率（2 张 = 反射 2 倍层数），卡面 hover 的 smartDescription 会显示当前倍数。
///
/// 反射写法照 <see cref="VoodooDollPower"/>：优先叠到敌人已有的同型 power，否则把减益克隆挂上去；
/// 防递归走 <c>_isReflecting</c> 闸（虽然反射目标是敌方、本 power 只监听自己身上的减益，
/// 正常不会回环——保留闸是防第三方/异常链路）。
/// 不反射的名单统一在 <see cref="DebuffReflection"/>（玩家专属机制减益 + 孤注一掷）。
///
/// ⚠️ 层数口径：敌人获得的层数 = 你获得的层数 × 本 power 层数。
/// </summary>
public sealed class PoisonFightPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>反射的重入闸。</summary>
    private bool _isReflecting;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (_isReflecting) return;
        if (power.Owner != Owner) return;
        if (!power.IsDebuffAmount(amount)) return;
        if (power is ITemporaryPower) return;
        if (!DebuffReflection.CanReflect(power)) return;
        if (Owner.CombatState is not { } combatState) return;

        //增量可为负（失去力量/敏捷：AllowNegative power 的负数增量也算减益）。
        //不能把负增量当"非减益"跳过——否则"失去力量/敏捷"不会反射（2026-12-03 玩家报）。
        decimal total = amount * Amount;
        if (total == 0m) return;

        _isReflecting = true;
        try
        {
            foreach (Creature enemy in combatState.GetOpponentsOf(Owner).Where(e => e.IsAlive).ToList())
            {
                try
                {
                    PowerModel? existing = PowerCmd.FindExistingInstanceForStacking(power, enemy, power.Applier);
                    if (existing != null)
                    {
                        await PowerCmd.ModifyAmount(choiceContext, existing, total, power.Applier, cardSource);
                    }
                    else
                    {
                        PowerModel clone = (PowerModel)power.ClonePreservingMutability();
                        await PowerCmd.Apply(choiceContext, clone, enemy, total, power.Applier, cardSource);
                    }
                }
                catch (Exception e)
                {
                    Godot.GD.PushError($"[StS2Mod] 以毒攻毒反射异常({power.GetType().Name} -> {enemy.LogName}): {e}");
                }
            }
        }
        finally
        {
            _isReflecting = false;
        }
    }
}
