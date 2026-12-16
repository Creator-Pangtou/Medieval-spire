using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 审判光环（Judgment Aura）——稀有攻击：2 费，光环。
/// 光环效果：对随机敌人造成 7 点伤害，然后随机触发一个光环堆中的**其他**光环效果。
///
/// 升级**不再加伤害**：改成把选中的那个其他光环触发 **2 次**（卡面在末尾补「2次」）。
///
/// 排除自己，避免「触发 → 选中自己 → 再触发」的递归（同名牌会被替换，
/// 所以场上最多一张审判光环）。伤害走光环实时结算：打出那一次是正常攻击管线
/// （吃活力/附魔/荆棘反伤），光环触发屏蔽荆棘；
/// 随机选光环走 <c>Rng.CombatCardGeneration</c>，多人一致。
/// 打出那一次的目标由玩家选择（<see cref="PaladinAuraCard.PickSingleTarget"/>），
/// 回合开始的触发仍然随机。
/// </summary>
public sealed class JudgmentAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    public JudgmentAura()
        // 打出那一次沿用玩家选的目标（正常出牌），回合开始触发仍然随机。
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        Creature? target = PickSingleTarget();
        if (target != null)
        {
            await DealAuraDamage(choiceContext, [target], DynamicVars.Damage.BaseValue);
        }

        CardPile pile = AuraPile.Aura.GetPile(Owner);
        // 除了自己，也要排除"正在触发中的牌"：「神授之术」把神圣新星变成光环后，
        // 审判光环 ↔ 神圣新星会互相挑中形成异步环（战斗卡死、无异常日志）。
        List<CardModel> candidates = pile.Cards
            .Where(card => card != this
                && card.Pile?.Type == AuraPile.Aura
                && !AuraTriggerGuard.IsActive(card))
            .ToList();
        if (candidates.Count == 0) return;

        Rng rng = Owner.RunState.Rng.CombatCardGeneration;
        CardModel chosen = candidates[rng.NextInt(candidates.Count)];

        // 升级前触发 1 次，升级后同一个光环触发 2 次（伤害不变）。
        int times = IsUpgraded ? 2 : 1;
        for (int i = 0; i < times; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding) break;

            if (chosen is PaladinAuraCard aura)
            {
                await aura.TriggerAuraAndNotify(choiceContext);
            }
            else if (GenericAura.StateFor(chosen) != null)
            {
                await GenericAura.Trigger(choiceContext, chosen);
            }
        }
    }
}
