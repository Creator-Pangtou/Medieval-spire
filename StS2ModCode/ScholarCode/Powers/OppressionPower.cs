using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 「精神压迫」的减益：**法术版的易伤**（作者 2026-11-25 口径）。
///
/// · 受到的来自**法术牌**的伤害**固定 ×1.5（+50%）**，与层数无关；
/// · **层数 = 剩余回合数**——照本体易伤 `VulnerablePower` 的写法
///   （Debuff / Counter + 敌方回合结束 `PowerCmd.TickDownDuration`），
///   重复施加是**叠回合数**，不是叠伤害百分比；
/// · 判据：`cardSource` 是不是**带法术词条的牌**——
///   · 法术牌本体/攻击命令的 cardSource 就是那张牌；
///   · 法术牌的**守藏伤害**也把牌自己传给 `CreatureCmd.Damage`（如寻敌法球）；
///   · **附加法球**这类"法术能力牌"的 power 伤害，本模组已改成把打出的法术牌作为 cardSource
///     传入（设计稿注明这类伤害要算）。
///
/// 单次打出只上 1 回合：覆盖当前这个玩家回合；在敌方回合结束扣 1 层
/// （与易伤同款，所以再打一张就顺延到下一个玩家回合）。
/// </summary>
public sealed class OppressionPower : ScholarPower
{
    /// <summary>每次施加的回合数（1 = 只覆盖"本回合"）。</summary>
    public const decimal TurnsPerPlay = 1m;

    /// <summary>法术伤害倍率（+50%），与层数无关；本地化文案里的 50% 要跟它保持一致。</summary>
    private const decimal SpellDamageMultiplier = 1.5m;

    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner) return 1m;
        if (cardSource is null || !SpellRules.IsSpell(cardSource)) return 1m;

        return SpellDamageMultiplier;
    }

    /// <summary>易伤同款：敌方回合结束时剩余回合数 -1，扣完移除。</summary>
    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy) return;

        await PowerCmd.TickDownDuration(this);
    }
}
