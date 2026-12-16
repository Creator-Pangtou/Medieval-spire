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

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 黑夜使者（Nightbringer）：**每当你生成一张非黑色牌，对随机敌人造成 <c>Amount</c> 点伤害**。
/// 层数 = 每次触发打多少（打出第二张就叠成两倍，与吟游「天籁」同款）。
///
/// ## 触发点是 `AfterCardGeneratedForCombat`
/// 本体的钩子文档写得很清楚：*"Runs after a player generated a card for combat pile…
/// because the player explicitly generated it themselves, **excluding status cards that are applied
/// by enemies**"* —— 正合"**你**生成"的口径（敌人塞给你的诅咒/状态不算），
/// 而且它就在 `CardPileCmd.AddGeneratedCardToCombat` 的收尾处派发，本模组所有"生成"效果
/// （顺手牵羊 / 一掷千金 / 暗藏危机 / 一应俱全 / 备用工具 / 偷梁换柱…）都走这条路径 ✓。
///
/// ⚠️ `creator` 那一位要判：钩子对**双方**生成都会广播，只有 `creator == Owner.Player` 才是"自己生成"。
///
/// ## 伤害口径照抄「天籁」
/// 随机敌人走 `Rng.CombatTargets`（与原版所有随机选敌同一条流，多人同步）；
/// `ValueProp.Unpowered` = **不吃力量/技巧**（这是"状态造成"的伤害，不是攻击牌的伤害），
/// 与天籁/血铠那批一致。
/// ⚠️ 本钩子**没有** `choiceContext` 参数（签名就是 `(card, creator)`），所以要自己造一个
/// `ThrowingPlayerChoiceContext` —— 与「目光长远」在 `BeforeCombatStart` 里的做法相同。
/// </summary>
public sealed class NightbringerPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每次触发造成的伤害。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (creator != Owner.Player) return;
        if (!FinessePower.IsMyNonBlackCard(card, Owner)) return;
        if (Owner.CombatState is not { } combatState) return;
        if (combatState.RunState is not { } runState) return;

        //先 ToList 快照再选目标：生成牌的过程中可能有人死、战斗可能结束。
        List<Creature> enemies = [.. combatState.GetOpponentsOf(Owner).Where(enemy => enemy.IsAlive)];
        if (enemies.Count == 0) return;

        Creature target = enemies[runState.Rng.CombatTargets.NextInt(enemies.Count)];

        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(), target, Amount, ValueProp.Unpowered, Owner);
    }
}
