using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 天籁（Aeolian）：每当你打出一张**乐曲**牌，对随机敌人造成层数点伤害。
///
/// 伤害走 <c>CreatureCmd.Damage(..., ValueProp.Unpowered, dealer, null)</c>——
/// **刻意不吃力量等加成**（设计稿明确要求）：<c>Unpowered</c> 不是"强化攻击"，
/// 力量/易伤之外的加成链不会碰它（对比：<c>TaintedPower</c> 就靠
/// <c>props.IsPoweredAttack()</c> 判断要不要加伤，我们这里正好落在那条线之外）。
/// 同时也是**可被格挡的普通伤害**（没带 <c>Unblockable</c>）。
///
/// 随机敌人走 <c>Rng.CombatTargets</c>——与原版所有随机选敌（BouncingFlask、CountdownPower
/// 等）同一条流，多人同步。
///
/// 触发点用 <c>AfterCardPlayed</c>，先 ToList 快照再选目标：出牌过程中可能有人死、
/// 战斗可能结束，边遍历边改集合会出问题。
/// </summary>
public sealed class AeolianPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player) return;
        if (!MelodyHelper.HasLocalKeyword(cardPlay.Card, BardKeywords.Melody)) return;
        if (Owner.CombatState is not { } combatState) return;
        if (combatState.RunState is not { } runState) return;

        List<Creature> enemies = [.. combatState.GetOpponentsOf(Owner).Where(e => e.IsAlive)];
        if (enemies.Count == 0) return;

        Creature target = enemies[runState.Rng.CombatTargets.NextInt(enemies.Count)];

        await CreatureCmd.Damage(choiceContext, target, Amount, ValueProp.Unpowered, Owner);
    }
}
