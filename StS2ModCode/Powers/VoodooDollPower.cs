using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 巫毒傀儡：挂在傀儡身上的反射标记。
///  - 傀儡受到伤害时，所有其他存活的敌人受到同等伤害（含傀儡自身之死的那一下）。
///  - 傀儡**被施加减益**时，所有其他存活的敌人获得同款减益（原生「痛苦」Misery 卡同款机制）。
/// 傀儡带爪牙标记（MinionPower，由卡牌施加）——不阻挡战斗结束。
/// </summary>
public sealed class VoodooDollPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>减益反射的重入闸——防止反射过程中再次触发自身（自反射无限递归）。</summary>
    private bool _isReflecting;

    /// <summary>
    /// 玩家专属 debuff（钩子直接访问 Owner.Player 的玩家状态，敌人身上会 NRE）与孤注一掷
    /// （转给敌人会秒杀）——减益反射时跳过。<b>名单统一在 <see cref="DebuffReflection"/></b>
    /// （巫毒傀儡 / 以毒攻毒共用），别在这里再抄一份。
    /// </summary>

    /// <summary>
    /// 傀儡受到伤害时，所有其他存活敌人受到同等伤害。
    ///
    /// 走 AfterDamageGiven 而不是 AfterDamageReceived：**致死那一下引擎会整体跳过 AfterDamageReceived**
    /// （CreatureCmd.cs:391-398 的 WasTargetKilled 分支），而 AfterDamageGiven（同文件 :389）死没死都照常广播
    /// ——这样致死/非致死是同一条路，不再需要 BeforeDeath 兜底。
    ///
    /// 反射伤害的 dealer 传 null：傀儡在致死那一下已经 0 血，而 CreatureCmd.Damage 开头有
    /// 「dealer 已死就直接返回」的守卫（CreatureCmd.cs:242）。旧写法在 BeforeDeath 里拿傀儡自己当 dealer，
    /// 正好被这条守卫静默吞掉——所以「一击击杀傀儡」从来没反射成功过。传 null 同时保证这次反射
    /// 不会触发玩家「造成伤害时」类能力（与旧写法用怪物当 dealer 的效果一致）。
    ///
    /// 口径：TotalDamage = 挡下的 + 实际掉的血；致死那一下即傀儡剩余血量（溢出部分不反射）。
    /// </summary>
    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        if (target != Owner) return;
        if (Owner.CombatState is not { } combatState) return;

        decimal damage = result.TotalDamage;
        if (damage <= 0m) return;

        //"所有敌人"= 傀儡的同侧队友（含真敌人与其它傀儡），排除自身。
        foreach (Creature other in combatState.GetTeammatesOf(Owner).Where(t => t.IsAlive && t != Owner).ToList())
        {
            MedievalSpire.CardEffects.CombatFlourish.Transfer(Owner, other, false);
            await CreatureCmd.Damage(choiceContext, other, damage, ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
        }
    }

    /// <summary>
    /// 傀儡被施加减益时，给所有其他存活敌人反射同款减益（原生 Misery 卡同款流程）。
    /// AfterPowerAmountChanged 的 amount 是**增量**——只反射 amount &gt; 0（新增/增加），不反射衰减。
    /// </summary>
    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        //重入闸：反射过程中不再触发（防自反射递归）。
        if (_isReflecting) return;
        //只处理傀儡身上的 power 变化。
        if (power.Owner != Owner) return;
        //只反射"被施加减益"，不反射减益的衰减/缓和。
        //按"本次增量"判定（原版 ArtifactPower/UnsettlingLamp 同款口径）：
        //普通减益被加上去（amount > 0）、负力量/敏捷被进一步压低（amount < 0）都算施加减益；
        //普通减益衰减、负力敏被缓和则不算。
        if (!power.IsDebuffAmount(amount)) return;
        //临时型减益（如延缓的减力）：克隆需配套 IgnoreNextInstance，直接跳过最稳。
        if (power is ITemporaryPower) return;
        //玩家专属 debuff：敌人身上会 NRE，跳过。
        if (!DebuffReflection.CanReflect(power)) return;
        if (Owner.CombatState is not { } combatState) return;

        _isReflecting = true;
        try
        {
            foreach (Creature other in combatState.GetTeammatesOf(Owner).Where(t => t.IsAlive && t != Owner).ToList())
            {
                try
                {
                    MedievalSpire.CardEffects.CombatFlourish.Transfer(Owner, other, true);
                    PowerModel? existing = PowerCmd.FindExistingInstanceForStacking(power, other, power.Applier);
                    if (existing != null)
                    {
                        await PowerCmd.ModifyAmount(choiceContext, existing, amount, power.Applier, cardSource);
                    }
                    else
                    {
                        //每个目标独立克隆（ApplyInternal 有 AssertMutable，实例不可复用）。
                        PowerModel clone = (PowerModel)power.ClonePreservingMutability();
                        await PowerCmd.Apply(choiceContext, clone, other, amount, power.Applier, cardSource);
                    }
                }
                catch (Exception e)
                {
                    //单个目标的反射异常不允许炸掉 power 变化流程（黑名单无法覆盖模组/BaseLib 新增 power）。
                    Godot.GD.PushError($"[StS2Mod] VoodooDollPower 减益反射异常({power.GetType().Name} -> {other.LogName}): {e}");
                }
            }
        }
        finally
        {
            _isReflecting = false;
        }
    }
}
