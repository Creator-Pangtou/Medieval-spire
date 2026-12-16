using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 赃物（Loot）——盗贼的新机制：**战斗结束后，每层转化为 1 金币奖励**（用户拍板：进结算奖励界面，不是直接进钱包）。
///
/// 层数就是金币数，所以本体是可见的（玩家要盯着它涨）。
///
/// ## ⚠️ 必须挂 `AfterCombatEnd`，不能挂 `AfterCombatVictory`
/// `CombatManager.EndCombatInternal` 的精确顺序是：
/// <code>
///  2. await Hook.AfterCombatEnd(runState, combatState, room);   ← ✅ power 还在，这里是唯一窗口
///  6. foreach (player2) player2.AfterCombatEnd();               ← ❌ 里面有 Creature.RemoveAllPowersInternalExcept()，power 全没了
///  7. await Hook.AfterCombatVictory(runState, combatState, room); ← 到这一步 LootPower 已经不是监听者了，挂这儿等于永远不触发
/// </code>
/// 而奖励界面在两处之后才生成（`CombatRoom.OfferRoomEndRewards` → `RewardsSet` 读 `ExtraRewards`），
/// 存档（`SaveManager.SaveRun`）也在那之后 —— 所以在这里登记奖励**来得及、也会被存进档**。
///
/// 战败/逃跑时这两条钩子都不跑（`ProcessPendingLoss` 不触发 Hook），所以赃物只在打赢时变现 ✓ 合理。
/// </summary>
public sealed class LootPower : ThiefPower
{
    /// <summary>层数 = 金币数。</summary>
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner.Player is not { } player) return Task.CompletedTask;

        //固定额 GoldReward：构造时就填好 Amount，不需要 Populate（那个只有区间版才要）。
        //wasGoldStolenBack 保持默认 false —— 赃物是"战利品"，不是"被盗的钱还回来"，文案 key 不同。
        if (Amount > 0)
        {
            room.AddExtraReward(player, new GoldReward(Amount, player));
        }

        return Task.CompletedTask;
    }
}
