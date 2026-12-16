using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 止痛药：每回合（玩家回合）结束时，获得等同层数（Amount）的格挡。
/// 层数型（Counter）：重复打出叠加（7 → 14），每回合获得叠加后的格挡量。
/// 触发时机 = BeforeSideTurnEndVeryEarly（回合结束流程最早阶段，早于疫病结算）：
/// 疫病（PlaguePower）已在 BeforeSideTurnEndEarly 结算，中间隔着整个 VeryEarly，
/// 所以止痛药给的格挡**必然**先到位（不再依赖 power 施加先后）→ 自身的疫病伤害会被它抵消。
/// 失去最大生命值由卡牌在施放时执行。
/// </summary>
public sealed class PainkillerPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 回合结束最早阶段结算（早于疫病）：获得等同层数的格挡。
    /// 疫病在 BeforeSideTurnEndEarly，比本钩子晚一整个阶段，
    /// 因此止痛药格挡必然先于疫病伤害（疫病可被该格挡抵消）。
    /// </summary>
    public override async Task BeforeSideTurnEndVeryEarly(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        //只在自己的回合结束结算。
        if (!participants.Contains(Owner)) return;

        //Unpowered = 能力给的格挡：不吃敏捷加成，也不被脆弱削减（同原版韧性/奥利哈钢的口径）。
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}
