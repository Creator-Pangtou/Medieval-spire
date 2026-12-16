using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 悬赏赏金的**收据**：挂在击杀者身上，**层数 = 战斗结束后额外获得的金币**。
/// 由 <see cref="WantedPosterPower"/> 在敌人被击杀时发放（可以叠：一场里抢两个人头 = 两份赏金）。
///
/// 形制**逐条照本体 `RoyaltiesPower`**（"战斗结束后获得 Amount 金币"那张能力牌的载体）：
/// 唯一入口是 `AfterCombatEnd` 里的 `room.AddExtraReward(player, new GoldReward(...))` ——
/// 金币进的是**战后奖励列表**，所以它和本体的金币奖励走同一套界面/结算/加成。
///
/// **不显示图标**（<c>IsVisibleInternal = false</c>）：这是一张纯记账的收据，
/// 玩家看到的是战斗结束时多出来那笔金币；先例是吟游的 `BardExtraTurnPower` 与预谋的 `PremeditationPower`。
///
/// ⓘ 若击杀者中途倒下：power 随他一起走，这笔钱就不发了（本体 RoyaltiesPower 同样如此）。
/// </summary>
public sealed class BountyPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：多个人头的赏金累加。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>不画图标（纯记账收据）。</summary>
    protected override bool IsVisibleInternal => false;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner.Player is { } player)
        {
            room.AddExtraReward(player, new GoldReward(Amount, player));
        }
        return Task.CompletedTask;
    }
}
