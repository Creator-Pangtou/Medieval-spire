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
/// 傲慢：原版同步动作确认放弃本箱全部遗物后立即变化为「抛弃圣光」。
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
    /// 兼容旧存档、第三方宝箱离房判定以及变牌失败后的重试。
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

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room.RoomType == RoomType.Treasure && IsInDeck)
            ArroganceTreasureReminder.SetVisible(this, true);
        return Task.CompletedTask;
    }

    // CombatRoom 在 AfterRoomEntered 前就已把牌组复制进抽牌堆，必须在建堆前完成变化。
    public override Task BeforeRoomEntered(AbstractRoom room)
    {
        if (!IsInDeck) return Task.CompletedTask;
        ArroganceTreasureReminder.SetVisible(this, false);
        return StS2Mod_SkippedFloor >= 0 && Owner.RunState.TotalFloor != StS2Mod_SkippedFloor
            ? TransformMarked() : Task.CompletedTask;
    }

    internal static async Task CompleteSkip(Player player, int floor)
    {
        foreach (var card in player.Deck.Cards.OfType<Squander>().ToArray())
        {
            if (!card.IsInDeck || card.StS2Mod_SkippedFloor != floor) continue;
            ArroganceTreasureReminder.SetVisible(card, false);
            await card.TransformMarked();
        }
    }

    private async Task TransformMarked()
    {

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
    /// 只更新本层记录。上个宝箱变化失败时保留原楼层供后续重试。
    /// </summary>
    public static void OnRelicVote(Player player, bool skipped)
    {
        if (PileType.Deck.GetPile(player) is not { } deck) return;
        int floor = player.RunState.TotalFloor;

        int marked = 0;
        foreach (Squander card in deck.Cards.OfType<Squander>().ToList())
        {
            if (card.Pile?.Type != PileType.Deck) continue;
            if (card.StS2Mod_SkippedFloor >= 0 && card.StS2Mod_SkippedFloor != floor) continue;
            if (card.StS2Mod_SkippedFloor == (skipped ? floor : -1)) continue;
            card.StS2Mod_SkippedFloor = skipped ? floor : -1;
            marked++;
        }

        if (marked > 0)
        {
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 傲慢记录宝箱遗物投票: 玩家={player.NetId}, 跳过={skipped}, 楼层={floor}, 份数={marked}");
        }
    }
}
