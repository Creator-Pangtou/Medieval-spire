using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 疫病（Plague）——瘟疫医生的专属 debuff。
///
/// 效果：
///  1. 拥有者在其回合结束时，受到等同于疫病层数的伤害（可被格挡抵消——与原版束缚 Constrict 一致）。
///  2. 疫病层数不会像中毒那样随时间自然衰减——只有被净化/移除才会消失。
///  3. 拥有者死亡时，所有其他存活的敌人获得等同于其死去层数的疫病（瘟疫传播）。
///
/// 结算时机 = BeforeSideTurnEndEarly（回合结束流程第二段，比 VeryEarly 晚一段）：
///  放在 Early 是为了让"回合结束才发放的格挡"先到位——尤其「止痛药」
///  （PainkillerPower，VeryEarly 给格挡），使疫病伤害可被其抵消。
///  注意同段内 power 仍排在 relic 之前，所以"判定在 VeryEarly、给格挡在 Before"的
///  奥利哈钢（Orichalcum）那类遗物依旧挡不住疫病。
///  同段内与其它 power（如韧性 PlatingPower、beta 线的再生）的先后 = 施加先后（power 列表按施加顺序追加）。
///  注：0.107 线再生在 AfterSideTurnEnd（晚于本钩子），beta 线再生被前移到了 BeforeSideTurnEndEarly
///  → beta 上「自身疫病 vs 再生」同段，谁先看施加先后（0.107 上则必定先掉血后回血）。
///  回合结束时目标本回合的格挡**还在**（格挡只在生物自己回合开始的 AfterTurnStart 清空），
///  因此疫病伤害可以被格挡抵消（设计理念：结算时目标可用本回合攒的格挡防守）。
///  灾厄（DoomPower）在 BeforeSideTurnEnd 结算（处决）——Early 仍早于它，
///  否则灾厄先杀则疫病白挂。
///  死亡安全：回合结束流程的每个钩子循环都重新构建 listener 列表，死亡生物已被移除，
///  后续循环不会碰死尸（区别于回合开始流程——其快照循环会碰死尸导致 NRE）。
///
/// 传播在**整轮 Hook.AfterDeath 分发结束后**统一结算一次（见 <see cref="Patches.PlagueSpreadPatch"/>）：
///  任何死亡来源（疫病结算、普通攻击、AoE 等）都在死亡瞬间传播给同 side 存活敌人。
///  为什么不再挂在"死者自己那只 PlaguePower 的 AfterDeath"上：那条路依赖①该 power 出现在
///  引擎的监听者列表里、②它那个监听任务在校验点之前跑完。装了会在 AfterDeath 上挂
///  `__result` 兼容补丁的第三方 mod（玩家反馈的藏宝窟/耻辱）后，两端 Harmony 补丁顺序不同
///  会让这条链被覆盖或推迟到 checksum 之后 → 联机状态分叉（2026-11-29 双方日志：唯一差异
///  就是两只存活怪身上的 PLAGUE 层数）。
///  现在由 Hook.AfterDeath 的 prefix 快照死亡层数、postfix 链在整轮分发之后 Apply；
///  调用方（CreatureCmd.Kill）会 await 这条链，保证下一个 checksum 之前一定完成。
///  Apply 用 ThrowingPlayerChoiceContext（不可暂停；第三方监听者若要玩家选择就抛异常，
///  由逐目标 try/catch 兜住），避免传播被暂停拆到校验点两侧。
///  传播的疫病下回合结束时才开始结算。
///
/// 注意：瘟疫医生自己也可能获得疫病（自己的卡、敌人施加等）。
///
/// 事件（供模组 power 监听，如蔓延/收集组织）：
///  <see cref="PlagueTriggered"/>：疫病结算伤害后广播（回合结束结算、加速恶化等任何来源）。
///  <see cref="PlagueKilled"/>：生物死于疫病结算伤害时广播。
/// </summary>
public sealed class PlaguePower : StS2Power
{
    /// <summary>疫病结算伤害后触发（任意结算来源）。参数：受伤害生物、伤害量。</summary>
    public static event Action<Creature, decimal>? PlagueTriggered;

    /// <summary>生物死于疫病结算伤害时触发。参数：死去的生物。</summary>
    public static event Action<Creature>? PlagueKilled;

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    //debuff 层数用红色显示（同脆弱/易伤等）。
    public override Color AmountLabelColor => PowerModel._debuffAmountLabelColor;

    /// <summary>
    /// 统一的疫病结算伤害：**可被格挡抵消**（普通伤害，与原版束缚 Constrict 一致）、不吃力量，
    /// 并广播触发/击杀事件。所有"触发疫病"的代码路径（回合结束结算、加速恶化等）都应走这里。
    /// </summary>
    public static async Task DealDamage(PlayerChoiceContext choiceContext, Creature target, decimal amount, Creature? dealer)
    {
        using (MedievalSpire.CardEffects.CyanPlague.Entry.BeginTick(target))
        {
            await CreatureCmd.Damage(choiceContext, target, amount, ValueProp.Unpowered, dealer, null, null);
        }

        PlagueTriggered?.Invoke(target, amount);
        if (target.IsDead)
        {
            PlagueKilled?.Invoke(target);
        }
    }

    /// <summary>
    /// 回合结束时结算：受等同于层数的伤害（**可被格挡**）。层数不衰减。
    ///
    /// 结算时机 = BeforeSideTurnEndEarly（回合结束流程第二段）：
    /// 止痛药等"回合结束发格挡"的 VeryEarly 效果已先结算 → 其格挡可抵消疫病伤害；
    /// 灾厄（DoomPower）在 BeforeSideTurnEnd 结算（处决）——Early 仍早于它，
    /// 否则灾厄先杀则疫病白挂。Early 结算时目标本回合的格挡还在
    /// （格挡只在回合开始的 AfterTurnStart 清空），伤害可被格挡抵消。
    ///
    /// 死亡安全：回合结束流程的每个循环（VeryEarly/Early/BeforeSideTurnEnd/AfterSideTurnEnd）
    /// 都重新构建 listener 列表，死亡生物已被移除 → 后续循环不会碰死尸；
    /// Early 循环内快照残留的死尸 power 也极少（原版 PlatingPower 等）。
    /// 死亡传播由 <see cref="AfterDeath"/> 在死亡瞬间直接完成。
    /// </summary>
    public override async Task BeforeSideTurnEndEarly(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;
        //防多来源结算竞态：拥有者已死则不再结算。
        if (Owner.IsDead) return;

        //造成等同层数的可格挡伤害（本次触发后层数维持不变）。
        await DealDamage(choiceContext, Owner, Amount, null);
    }

    /// <summary>
    /// 死亡传播的实际结算（由 <see cref="Patches.PlagueSpreadPatch"/> 在**原版 AfterDeath 分发任务**
    /// 完成后调用）。目标在此时才枚举同 side 的存活敌人——死亡途中召唤出来的敌人（如精英寄生体的
    /// 4 只扭动虫）因此**会**继承疫病。
    /// 跨端一致性由补丁保证：传播等的是原版分发任务（召唤/动画都在其中），而不是可能被第三方补丁
    /// 改过时序的最终 `__result`（2026-12-10 checksum 239 分叉，详见补丁类注释）。
    /// 串行 await；单个目标失败只记日志，绝不把死亡处理流程炸掉。
    /// </summary>
    internal static async Task SpreadAfterDeath(ICombatState combatState, CombatSide side, int plague)
    {
        if (plague <= 0) return;

        List<Creature> targets = combatState.Creatures
            .Where(c => c.Side == side && c.IsAlive)
            .ToList();
        if (targets.Count == 0) return;

        foreach (Creature other in targets)
        {
            try
            {
                //防御：目标在枚举与执行之间死亡时跳过，避免给尸体挂疫病。
                if (!other.IsAlive) continue;

                //Throwing 上下文：传播过程中没有玩家选择；第三方监听者若要选择则抛异常（下面兜住），
                //避免任务被暂停、传播跨过校验点（藏宝库/耻辱联机分叉的根因）。silent=true 不播特效。
                await PowerCmd.Apply<PlaguePower>(new ThrowingPlayerChoiceContext(), other, plague, null, null, silent: true);
            }
            catch (Exception e)
            {
                //传播异常不允许泄漏（会炸掉死亡处理流程）。
                GD.PushError($"[StS2Mod] PlaguePower 死亡传播异常: {e}");
            }
        }

        try
        {
            MainFile.Logger.Info($"[{MainFile.ModId}][plague-spread] side={side} amount={plague} targets={targets.Count}");
        }
        catch
        {
            //日志失败不影响结算。
        }
    }
}
