using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 延缓的代价：可见 debuff，在拥有者的下一个回合开始时，获得等同于层数的易伤，然后移除自身。
/// 与 InsidiousCursePower（阴狠的代价/延迟虚弱）对称，实现“延缓”卡牌的“自身在下回合获得易伤”。
/// 层数可被净化移除，与清除 debuff 机制形成联动。
/// </summary>
public sealed class DelayedVulnerablePower : StS2Power
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner)) return;

        //拥有者的回合开始：加上易伤，然后去掉这个计时器。
        bool alreadyHasVuln = Owner.HasPower<VulnerablePower>();
        var vuln = await PowerCmd.Apply<VulnerablePower>(new ThrowingPlayerChoiceContext(), Owner, Amount, null, null, true);
        //PowerCmd.Apply 对玩家获得的 debuff 自动设置 SkipNextDurationTick（跳过首次衰减，
        //用于敌人施加的 debuff 保证至少持续一整个玩家回合）。延缓的代价的易伤应在获得当回合
        //生效一回合（敌人回合结束正常衰减）——新获得的实例清除该标记，避免多持续一回合。
        if (vuln != null && !alreadyHasVuln)
        {
            vuln.SkipNextDurationTick = false;
        }
        await PowerCmd.Remove(this);
    }

}