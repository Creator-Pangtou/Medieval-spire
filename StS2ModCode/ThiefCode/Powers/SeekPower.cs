using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 寻觅的载体：**战斗结束后，卡牌奖励额外包含 <see cref="PowerModel.Amount"/> 张其他颜色的牌**
/// （层数可叠加：1 层 = 奖励 4 张，2 层 = 5 张）。
///
/// ## 它自己不改奖励，只"托孤"
/// 本 power 只负责在 <see cref="AfterCombatEnd"/> 把层数写进 <see cref="SeekRewards"/>；
/// 真正往奖励里追加卡的是 <see cref="Patches.SeekRewardPatch"/>（Harmony 挂在
/// `Hook.TryModifyCardRewardOptions` 上）。为什么不直接在本 power 里覆写那个钩子 ——
/// 因为它只遍历 **run 级**监听者，**power 不在名单里**，而且那时 power 已经被清掉了。
/// 详见 <see cref="SeekRewards"/> 的注释。
///
/// ## ⚠️ 时机：必须 `AfterCombatEnd`，不能 `AfterCombatVictory`
/// `CombatManager.EndCombatInternal` 的顺序是
/// `AfterCombatEnd`（:985）→ `player.AfterCombatEnd()`（:994，**这里清 power**）→ `AfterCombatVictory`（:996）。
/// 挂后者的 power 永远等不到调用（与「赃物」LootPower 同一个坑）。
///
/// 战败/逃跑时 `AfterCombatEnd` 不跑 —— 也就不会登记奖励 ✓ 合理（输了没有奖励界面）。
/// </summary>
public sealed class SeekPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 额外给的卡牌张数。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner.Player is not { } player) return Task.CompletedTask;

        SeekRewards.SetPending(player, Amount);
        return Task.CompletedTask;
    }
}
