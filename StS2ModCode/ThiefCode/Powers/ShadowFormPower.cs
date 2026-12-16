using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Vfx;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「暗影形态」的载体：**在你的回合结束时，给予所有敌人 <see cref="PowerModel.Amount"/> 层弱点**。
///
/// 层数 = 每张暗影形态给的弱点数（基础 2、升级 3；打第二张就叠上去）。
/// 回合结束的判据照「黑夜护佑」：`AfterSideTurnEnd` + `participants.Contains(Owner)`
/// （该钩子对双方回合都会广播，不判会在敌人回合结束时也触发）。
///
/// 暗影形态的常驻特效跟着本 power 走（<see cref="ShadowFormVfx"/>）：挂上时创建、移除时淡出；
/// 每次结算弱点时脉冲一下（<see cref="PulseVfx"/>）。
/// </summary>
public sealed class ShadowFormPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 回合结束时给全体敌人的弱点层数。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「弱点」→ 挂 power hover（power 不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    /// <summary>暗影形态的常驻特效（每个客户端各自创建，视觉-only）。</summary>
    private ShadowFormVfx? _vfx;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _vfx = ShadowFormVfx.TryCreate(this);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _vfx?.Stop();
        _vfx = null;
        return Task.CompletedTask;
    }

    /// <summary>自己的回合结束时给所有敌人上弱点。</summary>
    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;
        if (Owner.CombatState is not { } combatState) return;

        List<Creature> enemies = combatState.GetOpponentsOf(Owner).Where(enemy => enemy.IsAlive).ToList();
        if (enemies.Count == 0) return;

        PulseVfx();
        Flash();

        foreach (Creature enemy in enemies)
        {
            await PowerCmd.Apply<WeakpointPower>(choiceContext, enemy, Amount, Owner, null);
        }
    }

    /// <summary>每次结算弱点时让影子 / 描边闪一下。</summary>
    public void PulseVfx()
    {
        _vfx?.Pulse();
    }
}
