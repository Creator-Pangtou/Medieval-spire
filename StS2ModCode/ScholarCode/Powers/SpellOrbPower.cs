using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 附加法球（Bound Orb）：**每打出一张法术牌，对随机敌人造成 N 点伤害**（N = 层数）。
///
/// 施放这张能力牌本身也是法术，所以打出后立刻触发一次自己（设计稿明确要这个）。
/// 伤害走 `ValueProp.Unpowered`（不吃力量、不算攻击伤害），与本体 PanachePower 同口径；
/// 随机目标走 `Rng.CombatTargets`，多人两端一致。
/// </summary>
public sealed class SpellOrbPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player) return;
        if (cardPlay.Card.Owner != player) return;
        if (!Utils.SpellRules.IsSpell(cardPlay.Card)) return;
        if (Owner.CombatState is not { } state) return;

        Creature? target = player.RunState.Rng.CombatTargets.NextItem(state.HittableEnemies);
        if (target is null) return;

        Flash();
        // cardSource 传**打出的那张法术牌**：精神压迫（OppressionPower）要按"来源是法术牌"
        // 给这类能力伤害加成（设计稿注明附加法球的 power 伤害也算）。
        await CreatureCmd.Damage(
            choiceContext, target, Amount, ValueProp.Unpowered, Owner, cardSource: cardPlay.Card, cardPlay: null);
    }
}
