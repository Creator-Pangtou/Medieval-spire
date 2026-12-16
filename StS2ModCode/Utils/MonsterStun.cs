using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace StS2Mod.StS2ModCode.Utils;

/// <summary>
/// 统一的本体击晕入口：让「在怪物自己出招途中」触发的击晕也像吹哨一样，
/// 击晕结束后继续原本的招式序列，而不是把刚打完的那一招再打一遍。
///
/// 本体 <c>CreatureCmd.Stun(creature)</c> 的默认后续状态是
/// <c>MoveStateMachine.StateLog.Last()</c>（最后 roll 出来的一招）：
///  · 在玩家回合击晕（吹哨 / 骇鳗眼 / 草蜢翅膀 / 沙虫牙齿）时，Last 就是怪物已经亮出的意图，
///    击晕结束后照常打这一招——正确；
///  · 在**怪物自己出招途中**击晕（失衡被满格挡、荆棘反伤触发尖叫等）时，Last 是正在打的这一招，
///    默认行为会让它下回合重复这一招，而不是走状态机的下一招——玩家看到的就是「意图被影响了」。
/// 所以出招途中改为传入 <c>Last().GetNextState(...)</c>（与原版偷窃草蜢振翅落地同款口径）；
/// 其余时机返回 null 让本体走默认（与吹哨一致）。
/// </summary>
internal static class MonsterStun
{
    public static Task StunAsync(Creature creature)
    {
        string? nextMoveId = FollowUpId(creature);
        return nextMoveId is null
            ? CreatureCmd.Stun(creature)
            : CreatureCmd.Stun(creature, _ => Task.CompletedTask, nextMoveId);
    }

    /// <summary>
    /// 出招途中返回「状态机自然的下一个状态 id」；其余时机返回 null（交给本体默认）。
    /// 取不到状态机 / 历史为空 / GetNextState 返回空时同样退回默认。
    /// </summary>
    private static string? FollowUpId(Creature creature)
    {
        MonsterModel? monster = creature.Monster;
        if (monster is not { IsPerformingMove: true }) return null;

        MonsterMoveStateMachine? machine = monster.MoveStateMachine;
        if (machine is null || machine.StateLog.Count == 0) return null;

        string next = machine.StateLog[^1].GetNextState(creature, monster.RunRng.MonsterAi);
        return string.IsNullOrEmpty(next) ? null : next;
    }
}
