using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 加速恶化（Accelerate）——3 费技能，稀有卡。
/// 先给予所有敌人 6 层疫病，然后立即触发所有中毒和疫病 2 次（升级后获得保留）。
/// 注：中毒结算会消耗层数（每次触发后 -1，同原版中毒），疫病结算不消耗层数。
/// </summary>
public sealed class Accelerate : StS2Card
{
    private const string _ticksKey = "Ticks";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_ticksKey, 2m),
        //开头先给所有敌人上疫病：新加的层数也参与本次「触发所有疫病」的结算。
        new PowerVar<PlaguePower>(6m)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>(),
        HoverTipFactory.FromPower<PoisonPower>()
    ];

    public Accelerate()
        : base(3, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        if (Owner.Creature.CombatState is not { } combatState) return;

        List<Creature> enemies = combatState.GetOpponentsOf(Owner.Creature).Where(e => e.IsAlive).ToList();

        //开头：先给所有敌人 6 层疫病，再统一触发（新加的层数也会被下面的疫病触发结算）。
        foreach (Creature enemy in enemies)
        {
            if (enemy.IsAlive)
            {
                await PowerCmd.Apply<PlaguePower>(
                    choiceContext, enemy, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);
            }
        }

        foreach (Creature enemy in enemies)
        {
            int ticks = (int)DynamicVars[_ticksKey].BaseValue;
            //中毒触发 N 次：每次造成=当前层数伤害然后 -1 层（同原版）。
            //若毒伤致死，后续轮次不再对尸体结算（与疫病循环一致）。
            for (int i = 0; i < ticks; i++)
            {
                if (enemy.IsAlive && enemy.GetPower<PoisonPower>() is { } poison && poison.Amount > 0)
                {
                    await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), enemy, poison.Amount, ValueProp.Unblockable | ValueProp.Unpowered, Owner.Creature, null, null);
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Decrement(poison);
                    }
                }
            }

            //疫病触发 N 次：每次造成=层数伤害（疫病不消耗层数）。
            //走 PlaguePower.DealDamage 统一结算，使蔓延/收集组织等监听 power 也能生效。
            for (int i = 0; i < ticks; i++)
            {
                if (enemy.IsAlive && enemy.GetPower<PlaguePower>() is { } plague && plague.Amount > 0)
                {
                    await PlaguePower.DealDamage(new ThrowingPlayerChoiceContext(), enemy, plague.Amount, Owner.Creature);
                }
            }
        }
    }

    protected override void OnUpgrade()
    {
        //升级：获得保留（触发次数固定 2）。
        AddKeyword(CardKeyword.Retain);
    }
}