using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 变奏曲·活力：「变奏曲」在**升调**时获得的那个 power（2026-10-30 效果对调前属于迸发）。
/// 我方回合结束时，获得 Amount 层活力（层数就是每次给的层数，重复施加会叠加）。
///
/// 用 <c>AfterSideTurnEnd</c>——注意这是 **0.107.1 的钩子名**。
/// 反编译树（0.111）里叫 <c>BeforeSideTurnEnd</c>/<c>AfterSideTurnEnd</c> 且语义有位移，
/// 不能照抄；本写法对齐的是瘟疫医生 stable 树里 <c>PandemicPower</c> 等在 0.107.1 上跑通的用法。
/// </summary>
public sealed class SurgeVigorPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player) return;

        await PowerCmd.Apply<VigorPower>(choiceContext, Owner, Amount, Owner, null);
    }
}
