using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 涂药细针：每次造成**攻击伤害**，给予目标等同层数（Amount）的随机减益（中毒/灾厄/疫病）。
/// 层数 = 每次施加的层数（卡牌施放 3；重复打出叠加增强）。
/// </summary>
public sealed class CoatedNeedlePower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        //只认攻击伤害（原版 Envenom/PaperCuts 同款判定）：
        //能力/遗物/药水造成的 Unpowered 伤害不触发——否则会与原版「血肉戏法」（挂减益→造成伤害）互相触发成环。
        if (dealer != Owner || !props.IsPoweredAttack() || result.UnblockedDamage <= 0) return;
        if (Owner.CombatState?.RunState is not { } runState) return;

        //随机三种减益之一，各等同层数（Amount）。
        int roll = runState.Rng.CombatCardSelection.NextInt(3);
        if (roll == 0)
        {
            await PowerCmd.Apply<PoisonPower>(choiceContext, target, Amount, Owner, cardSource);
        }
        else if (roll == 1)
        {
            await PowerCmd.Apply<DoomPower>(choiceContext, target, Amount, Owner, cardSource);
        }
        else
        {
            await PowerCmd.Apply<PlaguePower>(choiceContext, target, Amount, Owner, cardSource);
        }
    }
}