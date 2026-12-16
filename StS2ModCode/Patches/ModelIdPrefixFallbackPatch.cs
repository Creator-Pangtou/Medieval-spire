using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils.Attributes;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 兜底：BaseLib 的模组 id 前缀没生效时，本模组自己的模型仍拿到正确的 entry。
///
/// 背景（2026-12-02 玩家 0.111 日志）：游戏启动时
/// <c>DuplicateModelException: ModelDb already contains ID CARD.SIDESTEP ...</c>，
/// 盗贼的「闪身」被判成与本体 <c>Models.Cards.Sidestep</c> 同 id，整个启动被中断。
/// 它的 entry 本应是 <c>STS2MOD-SIDESTEP</c> —— 这说明 BaseLib 的 <c>PrefixIdPatch</c>
/// （postfix <c>ModelDb.GetEntry</c>，按 ICustomModel / [CustomID] 改写 entry）在那台机器上
/// **整段没跑**。BaseLib 是逐类 try/catch 挂补丁的，单个补丁类挂载失败只有一行它自己的日志，
/// 游戏侧看到的就直接是模型重名。
///
/// 光靠「类名避开本体同名」只能保证不崩，但所有模型 id 会退化成裸类名，本地化键（按 entry）
/// 与存档引用全对不上。所以这里在 <c>ModelDb.GetId(Type)</c> 上再兜一层：
///  · 只处理本模组命名空间（<c>StS2Mod.*</c>）里的类型；
///  · 只在 entry 还是「原始 slug」时动手 —— BaseLib 正常工作时 entry 已被改写，这里完全 no-op；
///  · 规则与 BaseLib 的 PrefixIdPatch 完全一致：[CustomID] 原文优先，否则 前缀 + slug；
///  · 结果按 Type 缓存，热路径上只多一次字典查找。
///
/// 为什么挂 GetId 而不是 GetEntry：多个模组的 postfix 挂在同一个方法上时执行顺序不可控，
/// 若我们的 postfix 先跑，BaseLib 会再给已经带前缀的 entry 加一次前缀。而 GetId 内部**先**调
/// GetEntry 再返回，这里的 postfix 天然看到最终结果，不存在叠加风险。
/// （反过来，如果 GetEntry 被 JIT 内联进 GetId 导致 BaseLib 的 patch 被绕过，这里的 postfix
/// 仍能看到原始 slug，正好补上。）
/// </summary>
[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.GetId), new[] { typeof(Type) })]
internal static class ModelIdPrefixFallbackPatch
{
    /// <summary>每个本模组类型的「原始 slug」与「应有 entry」（算一次，之后只查字典）。</summary>
    private sealed record EntryInfo(string Raw, string Expected);

    private static readonly ConcurrentDictionary<Type, EntryInfo> EntryInfoCache = new();

    private static int _warned;

    [HarmonyPostfix]
    private static void RestoreEntry(Type type, ref ModelId __result)
    {
        // GetId 在战斗/序列化里调用频繁：先做最便宜的命名空间判断，非本模组类型直接放行。
        if (!IsModType(type)) return;

        EntryInfo info = EntryInfoCache.GetOrAdd(type, static t =>
        {
            string raw = StringHelper.Slugify(t.Name);
            CustomIDAttribute? attr = t.GetCustomAttribute<CustomIDAttribute>();
            string expected = attr is not null
                ? attr.ID
                : (t.IsAssignableTo(typeof(ICustomModel)) ? t.GetPrefix() + raw : raw);
            return new EntryInfo(raw, expected);
        });

        // BaseLib 正常时 entry 已经不是原始 slug（被改成了带前缀 / [CustomID] 的形态）——
        // 那种情况一律不插手，避免和它（或将来别的模组）抢方向盘。
        if (__result.Entry != info.Raw) return;
        if (info.Expected == info.Raw) return;

        __result = new ModelId(__result.Category, info.Expected);

        // 只报一次：真出现说明 BaseLib 的 PrefixIdPatch 挂了，值得在日志里点名。
        if (Interlocked.Exchange(ref _warned, 1) == 0)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] BaseLib 的模型 id 前缀补丁未生效，已由本模组兜底补回" +
                $"（首个：{type.Name} → {info.Expected}）。后续同类不再重复记录。");
        }
    }

    /// <summary>本模组的类型（namespace 根 = StS2Mod，与 BaseLib 取前缀的口径一致）。</summary>
    private static bool IsModType(Type type)
    {
        string? ns = type.Namespace;
        return ns == "StS2Mod" || (ns is not null && ns.StartsWith("StS2Mod.", StringComparison.Ordinal));
    }
}
