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
/// 阴狠的代价：可见的 debuff，在拥有者的下一个回合开始时，获得等同于层数的虚弱，然后移除自身。
/// 实现“阴狠”卡牌“自身在下回合获得 X 层虚弱”的效果。
/// 层数可被净化移除（比如瘟疫医生后续的清除 debuff 卡），与净化机制形成联动。
/// </summary>
public sealed class InsidiousCursePower : StS2Power
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner)) return;

        //拥有者的回合开始：加上虚弱，然后去掉这个计时器。
        //applier 传自身：这是"你给予自身减益"（茁壮成长等钩子按 applier == Owner 判定）；
        //cardSource 仍为 null（非出牌来源，避免不安油灯等"下一次出牌"类挂起）。
        bool alreadyHasWeak = Owner.HasPower<WeakPower>();
        var weak = await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), Owner, Amount, Owner, null, true);
        //PowerCmd.Apply 对玩家获得的 debuff 自动设置 SkipNextDurationTick（跳过首次衰减，
        //用于敌人施加的 debuff 保证至少持续一整个玩家回合）。阴狠的虚弱应在获得当回合生效
        //一回合（敌人回合结束正常衰减）——新获得的实例清除该标记，避免多持续一回合。
        if (weak != null && !alreadyHasWeak)
        {
            weak.SkipNextDurationTick = false;
        }
        await PowerCmd.Remove(this);
    }
}