using System.Collections.Generic;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 免费调香在“本次选择”期间跨补丁共享的临时状态。
/// 调香提交成功后登记 NetId；Hook.ShouldDisableRemainingRestSiteOptions 的前缀读到后强制返回 false，
/// 让游戏走“只移除本次选项、保留其余选项”的分支（不消耗休息处行动）。
/// 用集合而不是单个字段：多人休息处可能同时有两个玩家的选择流程交错。
/// 只在当前选择流程内使用，读完即清；流程失败/取消时由 ChooseOption 的收尾补丁清理。
/// </summary>
public static class FreeBlendRestSiteState
{
    private static readonly HashSet<ulong> SkipDisableFor = new();
    private static readonly object Gate = new();

    internal static void Reset()
    {
        lock (Gate) SkipDisableFor.Clear();
    }

    public static void MarkSkipDisable(ulong netId)
    {
        lock (Gate)
            SkipDisableFor.Add(netId);
    }

    /// <summary>Hook 前缀用：命中并移除。</summary>
    public static bool TryConsumeSkipDisable(ulong netId)
    {
        lock (Gate)
            return SkipDisableFor.Remove(netId);
    }

    public static void ClearSkipDisable(ulong netId)
    {
        lock (Gate)
            SkipDisableFor.Remove(netId);
    }
}
