using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Patches;

// RelicRewardChoices 0.3.18。直到开箱才查找可选模组，不要求加载顺序，也不修改其协议或候选池。
internal static class SquanderRelicChoices
{
    private const string ChoiceName = "RelicRewardChoices.Rewards.RelicRewardChoiceReward";
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Lazy<FieldInfo?> Active = new(() => AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "RelicRewardChoices")
        ?.GetType("RelicRewardChoices.Multiplayer.SharedTreasureCoordinator")
        ?.GetField("_active", BindingFlags.Static | BindingFlags.NonPublic));

    internal static bool HasProtocol => Active.Value != null;

    private static object? Field(object obj, string name) => obj.GetType().GetField(name, Members)?.GetValue(obj);
    private static object? Property(object obj, string name) => obj.GetType().GetProperty(name, Members)?.GetValue(obj);

    internal static object? Session(TreasureRoomRelicSynchronizer sync)
    {
        var session = Active.Value?.GetValue(null);
        return session != null && ReferenceEquals(Field(session, "Sync"), sync) ? session : null;
    }

    // 发生错误时，同一个「跳过」按钮实际执行重试。换轮时原版候选列表可能完全没变。
    internal static int? OfferRound(object session) =>
        Field(session, "Failure") == null && Field(session, "Finished") is false &&
        Field(session, "RoundReady") is true && Field(session, "Draft") is { } draft
            ? Property(draft, "Round") as int? : null;

    internal enum SharedVote { Other, Skip, Relic }

    // 必须在对方的 OnPicked 前识别本轮编码。最后一票会立刻清空所有票，且获胜者、
    // 无资格玩家和没有剩余候选的玩家在原版 _votes 里也都会变成空票。
    internal static SharedVote ReadVote(object session, int slot, int? index, bool locked)
    {
        if (index == null || Field(session, "Draft") is not { } draft) return SharedVote.Other;
        try
        {
            var type = draft.GetType();
            if (Property(draft, "Ready") is not false ||
                type.GetMethod("CanChoose", Members)?.Invoke(draft, [slot]) is not true ||
                type.GetMethod("Encode", Members) is not { } encode) return SharedVote.Other;
            if (encode.Invoke(draft, [null]) is int skip && index == skip) return SharedVote.Skip;
            // 已经放弃的玩家仍要发送动画完成、重试等控制消息，只拦截实际的改票。
            if (locked && Property(draft, "Available") is IEnumerable<int> available &&
                available.Any(i => encode.Invoke(draft, [i]) is int code && index == code))
                return SharedVote.Relic;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 无法识别共享宝箱投票: {e.GetBaseException().Message}");
        }
        return SharedVote.Other;
    }

    // 单人和多人个人宝箱都会标注 TreasureLifetime。战斗、事件和嵌套的普通遗物三选一没有此标记。
    internal static Reward? ChestChoice(RewardsSet set)
    {
        foreach (var reward in set.Rewards)
        {
            if (reward.GetType().FullName != ChoiceName || Property(reward, "TreasureLifetime") is not { } lifetime ||
                Property(lifetime, "IsEnded") is not false || Property(reward, "Candidates") is not ICollection { Count: > 0 })
                continue;
            return reward;
        }
        return null;
    }

    internal static bool CanSkip(Reward choice) =>
        !choice.SuccessfullySelected && Field(choice, "_obtainCompleted") is false &&
        Field(choice, "_state")?.ToString() == "CandidatesReserved";

    internal static async Task FinishPersonal(RewardsSet set, Reward choice, Task completed)
    {
        var player = set.Player;
        int floor = player.RunState.TotalFloor;
        await completed;
        // 返回候选窗口、只跳过金币、领取后回收剩余候选、回收失败等待重试均不算放弃。
        if (player.RunState.TotalFloor != floor || !ReferenceEquals(ChestChoice(set), choice) ||
            choice.SuccessfullySelected || Field(choice, "_state")?.ToString() != "Skipped" ||
            Field(choice, "_poolsReturned") is not true || Field(choice, "_obtainCompleted") is not false) return;
        Squander.OnRelicVote(player, true);
        await Squander.CompleteSkip(player, floor);
    }
}

// 本地、远端及先于奖励到达的缓冲消息最终都完成同一个任务。变牌由原本的 Offer 等待。
[HarmonyPatch(typeof(RewardsSetSynchronizer), nameof(RewardsSetSynchronizer.BeginRewardsSet))]
internal static class SquanderPersonalChestPatch
{
    [HarmonyPostfix]
    private static void Postfix(RewardsSet set, ref Task __result)
    {
        if (SquanderRelicChoices.ChestChoice(set) is not { } choice || !TreasureSkipButtonPatch.HasArrogance(set.Player))
            return;
        if (RunManager.Instance?.TreasureRoomRelicSynchronizer is { } sync)
            SquanderTreasureSkipInferencePatch.UsePersonalChest(sync, set.Player);
        __result = SquanderRelicChoices.FinishPersonal(set, choice, __result);
    }
}
