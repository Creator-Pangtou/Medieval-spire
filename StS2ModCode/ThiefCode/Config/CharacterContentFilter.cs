using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Character;
using StS2Mod.PaladinCode.Character;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Config;

/// <summary>
/// 角色开关的**模型级**落地：在 <see cref="ModelDb.Init"/> 取类型列表时把被关闭角色的
/// AbstractModel 子类全部过滤掉，于是它们根本不会被实例化、不会进入 ModelDb/卡池/图鉴，
/// 也不会参与 `ModelIdSerializationCache.Hash`。
///
/// 过滤口径（按命名空间）：
///  · `StS2Mod.StS2ModCode.*` → 瘟疫医生（主模组内容全部在这个命名空间下）；
///  · `StS2Mod.BardCode.*`    → 吟游诗人；
///  · `StS2Mod.PaladinCode.*` → 圣骑士；
///  · `StS2Mod.ThiefCode.*`   → 盗贼，**例外**保留 <see cref="FinessePower"/> /
///    <see cref="WeakpointPower"/>：瘟疫医生的随机药水/听诊器池会引用这两个 power，
///    它们不可见、不可选，只是别的角色的随机效果需要它们存在。
///
/// 另按 `[Pool]` 属性兜底：第三方卡若被显式塞进本模组某个角色的卡池，也会随该角色一起过滤。
///
/// ⚠️ **多人**：过滤会改变 `ModelIdSerializationCache.Hash`；游戏在 `InitialGameInfoMessage`
/// 里比对两端 hash，不一致直接以 `VersionMismatch` 拒绝加入。因此所有玩家的角色开关必须
/// 与主机完全一致——这正是我们要的硬约束，不需要额外做同步消息。
///
/// ⚠️ 过滤只发生在**启动时**；改设置后必须重启才能彻底移除/恢复。已有存档如果引用了被关闭
/// 的角色，可能因模型不存在而读不出来——设置页提示里已写明。
/// </summary>
internal static class CharacterContentFilter
{
    private static readonly Dictionary<Type, string> PoolOwners = new()
    {
        [typeof(PlagueDoctorCardPool)] = CharacterToggles.PlagueDoctorEntry,
        [typeof(PlagueDoctorRelicPool)] = CharacterToggles.PlagueDoctorEntry,
        [typeof(PlagueDoctorPotionPool)] = CharacterToggles.PlagueDoctorEntry,

        [typeof(BardCardPool)] = CharacterToggles.BardEntry,
        [typeof(BardRelicPool)] = CharacterToggles.BardEntry,
        [typeof(BardPotionPool)] = CharacterToggles.BardEntry,

        [typeof(ThiefCardPool)] = CharacterToggles.ThiefEntry,
        [typeof(ThiefRelicPool)] = CharacterToggles.ThiefEntry,
        [typeof(ThiefPotionPool)] = CharacterToggles.ThiefEntry,

        [typeof(PaladinCardPool)] = CharacterToggles.PaladinEntry,
        [typeof(PaladinVowCardPool)] = CharacterToggles.PaladinEntry,
        [typeof(PaladinRelicPool)] = CharacterToggles.PaladinEntry,
        [typeof(PaladinPotionPool)] = CharacterToggles.PaladinEntry,

        [typeof(TrainerMod.Content.TrainerCardPool)] = CharacterToggles.TrainerEntry,
        [typeof(TrainerMod.Content.TrainerRelicPool)] = CharacterToggles.TrainerEntry,
        [typeof(TrainerMod.Content.TrainerPotionPool)] = CharacterToggles.TrainerEntry,

        [typeof(ScholarCardPool)] = CharacterToggles.ScholarEntry,
        [typeof(ScholarRelicPool)] = CharacterToggles.ScholarEntry,
        [typeof(ScholarPotionPool)] = CharacterToggles.ScholarEntry,
    };

    public static bool IsExcluded(Type type)
    {
        try
        {
            string? ns = type.Namespace;
            if (ns != null)
            {
                if (IsUnder(ns, "StS2Mod.StS2ModCode"))
                    return !ThiefConfig.EnablePlagueDoctor;

                if (IsUnder(ns, "StS2Mod.BardCode"))
                    return !ThiefConfig.EnableBard;

                if (IsUnder(ns, "StS2Mod.PaladinCode"))
                    return !ThiefConfig.EnablePaladin;

                if (IsUnder(ns, "TrainerMod")) return !ThiefConfig.EnableTrainer;

                if (IsUnder(ns, "StS2Mod.ScholarCode"))
                    return !ThiefConfig.EnableScholar;

                if (IsUnder(ns, "StS2Mod.ThiefCode") && !ThiefConfig.EnableThief)
                {
                    //瘟疫医生的随机药水/听诊器池引用这两个 power；保留它们，角色本体仍然完全关闭。
                    if (type == typeof(FinessePower) || type == typeof(WeakpointPower))
                        return false;
                    return true;
                }
            }

            //兜底：第三方内容若被 [Pool] 显式挂到本模组某个角色的卡池/遗物池/药水池，也跟着过滤。
            PoolAttribute? pool = type.GetCustomAttribute<PoolAttribute>(inherit: true);
            if (pool?.PoolType is { } poolType
                && PoolOwners.TryGetValue(poolType, out string? owner)
                && !CharacterToggles.IsEnabled(owner))
            {
                return true;
            }
        }
        catch (Exception e)
        {
            //单个类型判断失败绝不能连坐整个启动：记一条日志，保留该类型。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 角色开关过滤 {type.FullName} 失败: {e.Message}");
        }

        return false;
    }

    private static bool IsUnder(string ns, string root) =>
        ns == root || ns.StartsWith(root + ".", StringComparison.Ordinal);
}

/// <summary>
/// 在 `ModelDb.AllAbstractModelSubtypes` 的 getter 末尾过滤。`ModelDb.Init` 就是用它来
/// 逐个 `Activator.CreateInstance` 的；过滤后的数组意味着被关闭角色的模型从源头就不存在。
/// </summary>
[HarmonyPatch(typeof(ModelDb), "get_AllAbstractModelSubtypes")]
internal static class CharacterContentFilterPatch
{
    private static bool _logged;

    [HarmonyPostfix]
    private static void Filter(ref Type[] __result)
    {
        try
        {
            if (!CharacterToggles.AnyDisabled) return;

            Type[] filtered = __result.Where(t => !CharacterContentFilter.IsExcluded(t)).ToArray();
            int removed = __result.Length - filtered.Length;
            if (removed == 0) return;

            __result = filtered;
            if (_logged) return;

            _logged = true;
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 角色开关：ModelDb 过滤 {removed} 个未启用角色的模型类型"
                + $"（瘟疫医生={(ThiefConfig.EnablePlagueDoctor ? "开" : "关")}，"
                + $"吟游诗人={(ThiefConfig.EnableBard ? "开" : "关")}，"
                + $"盗贼={(ThiefConfig.EnableThief ? "开" : "关")}，"
                + $"圣骑士={(ThiefConfig.EnablePaladin ? "开" : "关")}，"
                + $"学者={(ThiefConfig.EnableScholar ? "开" : "关")}，"
                + $"驯兽师={(ThiefConfig.EnableTrainer ? "开" : "关")}）");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 角色开关：ModelDb 类型过滤失败: {e.Message}");
        }
    }
}

/// <summary>
/// `ModelIdSerializationCache.Init` **不经过** `ModelDb.AllAbstractModelSubtypes`；它直接对每个
/// mod 程序集调用 `ReflectionHelper.GetSubtypesFromAssembly(assembly, typeof(AbstractModel))`。
/// 如果只过滤 ModelDb 的 getter，被关闭角色的类型仍会进入序列化缓存（entry 表 + Hash），
/// 多人 hash 就不会变化，开关不一致也拦不住。
///
/// 所以在 `GetSubtypesFromAssembly` 的返回值上再过滤一次：`ModelIdSerializationCache` 拿到的
/// 类型集合与 `ModelDb.Init` 一致，Hash/entry net-id 都会随开关变化；游戏随后在
/// `InitialGameInfoMessage` 里比对 hash，不一致直接拒绝加入。
/// </summary>
[HarmonyPatch(typeof(ReflectionHelper), nameof(ReflectionHelper.GetSubtypesFromAssembly))]
internal static class CharacterContentFilterReflectionPatch
{
    [HarmonyPostfix]
    private static void Filter(ref IEnumerable<Type> __result, Type parentType)
    {
        try
        {
            if (!CharacterToggles.AnyDisabled) return;
            if (parentType == null || !typeof(AbstractModel).IsAssignableFrom(parentType)) return;

            __result = __result.Where(t => !CharacterContentFilter.IsExcluded(t));
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 角色开关：序列化缓存类型过滤失败: {e.Message}");
        }
    }
}
