using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 「**1 回合内**获得 N 点韧性」的借条（坚定打击 / 高阶光环的格挡选项）。
///
/// 与 <see cref="TemporaryTenacityPower"/>（本回合结束撤退）的唯一区别是撤退时点：
/// 这份借条撑过敌方回合，在你**下回合开始时**才自灭并把真韧性扣回——
/// 所以敌方攻击时韧性仍然生效，能真正减伤。
/// 来源牌由子类/默认值决定（本类默认沿用基类的坚定打击）。
/// </summary>
public class OneTurnTenacityPower : TemporaryTenacityPower
{
    /// <summary>本回合结束不撤退（保留到下一次自己回合开始）。</summary>
    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
        => Task.CompletedTask;

    /// <summary>自己回合开始时撤退（此时上一次敌方回合已经结束）。</summary>
    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner)) return;
        await ReturnBorrowedTenacityAsync(choiceContext);
    }

    public override string CustomPackedIconPath =>
        "temporary_tenacity_power.png".PowerImagePath();

    public override string CustomBigIconPath =>
        "temporary_tenacity_power.png".BigPowerImagePath();
}
