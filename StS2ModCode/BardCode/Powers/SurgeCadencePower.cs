using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 变奏曲·韵律：「变奏曲」在**降调**时获得的那个 power（2026-10-30 效果对调前属于迸发）。
/// 我方回合结束时，获得 Amount 层韵律（层数就是每次给的层数，重复施加会叠加）。
///
/// 与 <see cref="SurgeVigorPower"/> 是同一套写法的两份——故意做成**两个 power**，
/// 而不是一个 power 带模式开关：玩家要在状态栏一眼看出自己拿到的是哪一种，
/// 一个条目没法表达这件事。
///
/// 钩子用 <c>AfterSideTurnEnd</c>——0.107.1 的名字（理由见 SurgeVigorPower 的注释）。
/// </summary>
public sealed class SurgeCadencePower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player) return;

        await PowerCmd.Apply<CadencePower>(choiceContext, Owner, Amount, Owner, null);
    }
}
