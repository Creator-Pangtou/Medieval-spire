using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 免费调香的休息处流程（2026-12-03）。
///
/// 有免费次数且没有微型帐篷时：
///  · 调香/其他选项成功后都不结束休息处（Hook.ShouldDisable... 强制 false）；
///  · 调香：只移除调香按钮，其他选项保留；次数在 BlendRestSiteOption.OnSelect 里扣；
///  · 其他选项：原版只移除本次选项，这里在 ChooseOption 完成后把其余非调香选项删掉，
///    只留下调香按钮（即“其他操作不会让调香按钮消失”，但也不额外送其他行动）。
/// 微型帐篷下不强制、不扣次数，完全走原版“可选任意数量选项”。
/// </summary>
internal static class FreeBlendRestSitePatchLog
{
    public static void Warn(string msg) => MainFile.Logger.Warn($"[{MainFile.ModId}] {msg}");
}

/// <summary>
/// 清理上一间火堆的等待和免费标记。
/// </summary>
[HarmonyPatch(typeof(RestSiteSynchronizer), nameof(RestSiteSynchronizer.BeginRestSite))]
internal static class BlendSessionRestSiteResetPatch
{
    // 在原方法处理缓冲的选项消息前重置，避免清掉刚建立的等待。
    [HarmonyPrefix]
    private static void Prefix() => BlendSession.ClearTransient();
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ShouldDisableRemainingRestSiteOptions))]
internal static class FreeBlendShouldDisablePatch
{
    [HarmonyPrefix]
    private static bool Prefix(Player player, ref bool __result)
    {
        try
        {
            //本次调香已提交：不结束休息处，让原版走 else 分支只移除调香按钮。
            if (FreeBlendRestSiteState.TryConsumeSkipDisable(player.NetId))
            {
                __result = false;
                return false;
            }

            //还有免费次数且调香按钮仍在：选任何选项都不结束休息处。
            if (SpiceLoadout.GetFreeBlends(player) > 0
                && !BlendRestSiteOption.HasMiniatureTent(player)
                && HasBlendOption(player))
            {
                __result = false;
                return false;
            }
        }
        catch (Exception e)
        {
            FreeBlendRestSitePatchLog.Warn($"免费调香 Hook 前缀失败: {e.Message}");
        }
        return true;
    }

    private static bool HasBlendOption(Player player)
    {
        try
        {
            return RunManager.Instance?.RestSiteSynchronizer?
                .GetOptionsForPlayer(player)
                .Any(o => o is BlendRestSiteOption) == true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>
/// 原版跳过或掉线时停止等待。正常取消由原版选择消息传递。
/// </summary>
[HarmonyPatch]
internal static class BlendSessionRestSiteAbortPatch
{
    // 位置绑定而不是参数名：两棵树的本体参数名不保证一致，名字猜错是运行时才炸的错。
    // ⚠️ `HandleRestSiteSkippedMessage(RestSiteSkippedMessage message, ulong senderId)`——
    // NetId 在**第 2 个**参数（__1）。写成 `ulong __0` 会让 Harmony 用 ulong 去接
    // RestSiteSkippedMessage，挂载直接抛 "Common Language Runtime detected an invalid program"，
    // 整个补丁类失效（2026-12-05 实机日志确认过）。
    [HarmonyPatch(typeof(RestSiteSynchronizer), "HandleRestSiteSkippedMessage")]
    [HarmonyPostfix]
    private static void OnRestSiteSkipped(ulong __1) =>
        Abort(__1, "离开休息处（skip 消息）");

    [HarmonyPatch(typeof(RestSiteSynchronizer), "OnPeerDisconnected")]
    [HarmonyPostfix]
    private static void OnPeerDisconnected(ulong __0) =>
        Abort(__0, "玩家掉线");

    private static void Abort(ulong netId, string reason)
    {
        try
        {
            BlendSession.AbortPending(netId, reason);
        }
        catch (Exception e)
        {
            FreeBlendRestSitePatchLog.Warn($"调香等待中止兜底失败: {e.Message}");
        }
    }
}

/// <summary>
/// ChooseOption 是每个 peer 都会跑的确定性流程：
///  · Prefix 记录本次选的是不是调香、当时有没有免费次数、有没有帐篷、调香按钮是否还在；
///  · Postfix 在原版移除/清空选项之后，把“非调香选项被选中”时剩下的非调香选项删掉，只留调香按钮。
/// 这样多人各端的 options 列表仍然逐端一致。
/// </summary>
[HarmonyPatch]
internal static class FreeBlendChooseOptionPatch
{
    private sealed class State
    {
        public bool IsBlend;
        public bool HadFree;
        public bool HasTent;
        public bool BlendPresent;
    }

    private static MethodBase? TargetMethod() =>
        AccessTools.Method(typeof(RestSiteSynchronizer), "ChooseOption", new[] { typeof(Player), typeof(int) });

    [HarmonyPrefix]
    private static void Prefix(RestSiteSynchronizer __instance, Player player, int optionIndex, out State __state)
    {
        __state = new State();
        try
        {
            IReadOnlyList<RestSiteOption> options = __instance.GetOptionsForPlayer(player);
            __state.BlendPresent = options.Any(o => o is BlendRestSiteOption);
            if (optionIndex >= 0 && optionIndex < options.Count)
                __state.IsBlend = options[optionIndex] is BlendRestSiteOption;
            __state.HadFree = SpiceLoadout.GetFreeBlends(player) > 0;
            __state.HasTent = BlendRestSiteOption.HasMiniatureTent(player);
        }
        catch (Exception e)
        {
            FreeBlendRestSitePatchLog.Warn($"免费调香 ChooseOption 前缀失败: {e.Message}");
        }
    }

    [HarmonyPostfix]
    private static void Postfix(RestSiteSynchronizer __instance, Player player, State __state,
        ref Task<bool> __result)
    {
        Task<bool> original = __result;
        __result = AfterAsync(__instance, player, __state, original);
    }

    private static async Task<bool> AfterAsync(RestSiteSynchronizer synchronizer, Player player,
        State state, Task<bool> original)
    {
        bool success;
        try
        {
            success = await original;
        }
        catch
        {
            ClearSkipFlag(player);
            throw;
        }

        //失败/取消时 Hook 不会执行，清掉可能残留的强制标记。
        ClearSkipFlag(player);

        if (!success)
            return false;

        //非调香选项成功后：只保留调香按钮（“其他操作不会让调香按钮消失”）。
        if (!state.IsBlend && state.HadFree && !state.HasTent && state.BlendPresent)
        {
            try
            {
                IReadOnlyList<RestSiteOption> options = synchronizer.GetOptionsForPlayer(player);
                if (options is List<RestSiteOption> list)
                    list.RemoveAll(o => o is not BlendRestSiteOption);
            }
            catch (Exception e)
            {
                FreeBlendRestSitePatchLog.Warn($"免费调香选项清理失败: {e.Message}");
            }
        }
        return true;
    }

    private static void ClearSkipFlag(Player player)
    {
        FreeBlendRestSiteState.ClearSkipDisable(player.NetId);
    }
}

/// <summary>调香按钮下方显示剩余免费调香次数。</summary>
[HarmonyPatch(typeof(NRestSiteButton), nameof(NRestSiteButton._Ready))]
internal static class FreeBlendButtonLabelPatch
{
    [HarmonyPostfix]
    private static void Postfix(NRestSiteButton __instance)
    {
        try
        {
            if (__instance.Option is not BlendRestSiteOption blend)
                return;
            if (BlendRestSiteOption.HasMiniatureTent(blend.Player))
                return;
            if (__instance.GetNodeOrNull<Label>("FreeBlendCount") != null)
                return;

            int count = blend.FreeBlendCount;
            LocString text = new("rest_site_ui", "OPTION_BLEND.free_count");
            if (!text.Exists())
                return;
            text.Add("count", count);

            Label label = new()
            {
                Name = "FreeBlendCount",
                Text = text.GetFormattedText(),
                Position = new Vector2(0f, 206f),
                Size = new Vector2(246.786f, 26f),
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = count > 0
                    ? new Color(0.95f, 0.82f, 0.4f)
                    : new Color(0.65f, 0.65f, 0.65f),
            };
            label.AddThemeFontSizeOverride("font_size", 18);
            __instance.AddChild(label);
        }
        catch (Exception e)
        {
            FreeBlendRestSitePatchLog.Warn($"免费调香按钮计数标签失败: {e.Message}");
        }
    }
}
