using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode;
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 傲慢（Squander）——誓言牌。主动跳过宝箱房间的遗物后，在**进入下一个房间**时
/// 变化为「抛弃圣光」。
///
/// 不在点跳过的瞬间变化：跳过之后仍可以返回拿遗物，只有真的进入别的房间才算数。
/// 投票由 <c>Patches/SquanderSkipVotePatch</c> 记录在
/// <see cref="StS2Mod_SkippedFloor"/>（[SavedProperty]，跨存档/跨联机一致）。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class Squander : PaladinVowCard
{
    /// <summary>衍生牌 hover：跳过后变化成的「抛弃圣光」。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<AbandonHolyLight>()
    ];

    private int _skippedFloor = -1;

    /// <summary>
    /// 主动跳过宝箱遗物时所在的楼层（<c>RunState.TotalFloor</c>）；-1 = 没有待生效的跳过。
    /// 只有进入**其他楼层**才变化——停留在同一间宝箱房（含读档回来）不触发，
    /// 因为跳过之后还可以反悔拿遗物，那时投票补丁会把它清回 -1。
    /// </summary>
    [SavedProperty]
    public int StS2Mod_SkippedFloor
    {
        get => _skippedFloor;
        set
        {
            AssertMutable();
            _skippedFloor = value;
        }
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (!IsInDeck) return;

        //堕落线提醒：进宝箱房时在屏幕右上角贴出这张牌；进其他房间时清掉。
        //⚠️ 必须单独兜异常：卡牌和遗物共用同一条 AfterRoomEntered 链（`RunState.IterateHookListeners`
        //先牌后遗物），这里的任何异常都会打断后面所有监听者——包括白银熔炉的宝箱计数
        //（`SilverCrucible.AfterRoomEntered`）和 `TreasureRoom.EnterInternal` 里的
        //`BeginRelicPicking()`，表现就是"宝箱永远是空的"。
        try
        {
            ArroganceTreasureReminder.OnRoomEntered(room, this);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 傲慢宝箱提醒显示失败（不影响房间流程）: {e.Message}");
        }

        if (StS2Mod_SkippedFloor < 0) return;
        if (Owner is not { } owner) return;
        if (owner.RunState.TotalFloor == StS2Mod_SkippedFloor) return;

        //⚠️ 变化失败时要保留标记、下一个房间重试。
        //`CardCmd.TransformTo` 中途会走 `Hook.ModifyCardBeingAddedToDeck` / `Hook.AfterCardChangedPiles`，
        //第三方模组（卡面/附魔类）在这些钩子里抛异常就会中断整次变化。以前标记在变化前就清掉了，
        //一次失败之后傲慢就永远不会再变化——玩家看到的正是"跳过了遗物但牌没变"。
        int skippedFloor = StS2Mod_SkippedFloor;
        try
        {
            StS2Mod_SkippedFloor = -1;
            CardPileAddResult? result = await CardCmd.TransformTo<AbandonHolyLight>(this);
            if (result.HasValue && result.Value.success)
            {
                MainFile.Logger.Info(
                    $"[{MainFile.ModId}] 傲慢变化为抛弃圣光（跳过记录楼层 {skippedFloor}）");
                return;
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 傲慢变化为抛弃圣光失败（下一个房间重试）: {e.Message}");
        }

        //没变换成功：原牌还在牌组里就把标记放回去，进下一个房间再试。
        try
        {
            if (Pile?.Type == PileType.Deck) StS2Mod_SkippedFloor = skippedFloor;
        }
        catch
        {
            //牌已被移出状态（变化进行到一半）时无法回写，忽略。
        }
    }

    /// <summary>
    /// 由 <c>Patches/SquanderSkipVotePatch</c> 在宝箱遗物投票确认后调用：
    /// 跳过 = 记下当前楼层；拿了遗物（包括跳过后反悔）= 清掉待生效标记。
    /// </summary>
    public static void OnRelicVote(Player player, bool skipped)
    {
        if (PileType.Deck.GetPile(player) is not { } deck) return;
        int floor = player.RunState.TotalFloor;

        int marked = 0;
        foreach (Squander card in deck.Cards.OfType<Squander>().ToList())
        {
            if (card.Pile?.Type != PileType.Deck) continue;
            card.StS2Mod_SkippedFloor = skipped ? floor : -1;
            marked++;
        }

        //只有牌组里真有傲慢时才打日志（其他角色/没有傲慢的玩家不刷屏），用于排查
        //"跳过了遗物但傲慢没变化"的报告：有这行 = OnPicked 走到了；没有 = 投票/跳过路径没到。
        if (marked > 0)
        {
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 傲慢记录宝箱遗物投票: 跳过={skipped}, 楼层={floor}, 份数={marked}");
        }
    }
}
