using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香料系统**对外扩展接口**（供其他模组使用，典型是「中古尖塔：海克斯符文」里涉及
/// 药材系统的符文）。全部是「追加型」能力：没注册任何 provider 时主模组行为与原来完全一致。
///
/// 三类扩展点：
///  1. <see cref="RegisterSlotBonusProvider"/>：给玩家增加装备槽位（例：符文「我不是药神」+3）。
///     返回值是**额外槽数**；实际槽数 = 香囊基础槽数（神秘 3 / 奇异 4）+ 各 provider 之和，
///     上限 <see cref="SpiceLoadout.HardMaxSlots"/>。槽数变化会同时作用于调香界面、收藏查看器、
///     回合效果解析（<see cref="SpiceLoadout.ResolveActive"/>）。
///     持久化：槽位清单本身存在玩家负载里（随存档/联机同步）；provider 只需按当前玩家状态
///     （通常是遗物）**纯函数**地返回数值即可——两端遗物一致 → 结果一致，不需要自己存状态。
///  2. <see cref="RegisterBossEquipCapProvider"/>：放宽「Boss 药材最多同时装备 1 件」的限制。
///     返回值是**在默认 1 件之外额外允许的件数**（例：允许同时装 3 件 → 返回 2）。
///     调香界面的拦截与装备表规范化都会使用这个上限。
///  3. <see cref="RegisterActiveSpiceContributor"/>：向 <see cref="SpiceLoadout.ResolveActive"/>
///     追加「实际生效」的药材条目——即使它没占装备槽。典型用法：符文「贤者之石」把玩家收藏中
///     **未装备**的药材全部视为生效。贡献条目里 <c>SkipEquipGate = true</c>，表示不受
///     「回合效果触发前校验仍在装备中」的闸门管辖（这类条目本来就不在装备表里）。
///
/// 另：<see cref="GrantFreeBlends"/> 直接给免费调香次数（符文「我不是药神」+3）。
///
/// 约定：
///  - 所有 provider/contributor 必须是**确定性纯函数**（只读玩家/局内状态，不写、不用本地随机），
///    多人锁步下两端分别执行，结果必须一致；异常一律被吞掉并记日志，不会影响战斗/UI。
///  - 贡献条目由贡献者自行做档位判定（<see cref="SpiceModel.AppliesToGrade"/>）与去重；
///    主模组只按返回顺序追加、并按同名效果各自结算（与多件同名药材叠加的既有口径一致）。
/// </summary>
public static class SpiceInterop
{
    private static readonly List<Func<Player, int>> SlotBonusProviders = new();
    private static readonly List<Func<Player, int>> BossCapProviders = new();
    private static readonly List<Func<Player, int, SachetGrade, IEnumerable<SpiceLoadout.ActiveSpice>>> ActiveContributors = new();

    /// <summary>
    /// provider 回调内若再读 <c>SachetRelic.SlotCount</c> / <see cref="SpiceLoadout.EffectiveMaxSlots"/>
    /// 会绕回 <see cref="GetSlotBonus"/>；用这个闸防止无限递归（二次进入按 0 计）。
    /// </summary>
    private static bool _insideSlotBonus;

    // ============ 槽位加成 ============

    /// <summary>注册额外槽位 provider（返回值 = 额外槽数；负数按 0 计）。</summary>
    public static void RegisterSlotBonusProvider(Func<Player, int> provider)
    {
        if (provider != null)
            SlotBonusProviders.Add(provider);
    }

    /// <summary>当前玩家的额外槽位数（各 provider 之和，钳制在 [0, HardMaxSlots - MaxSlots]）。</summary>
    public static int GetSlotBonus(Player? player)
    {
        if (player == null || SlotBonusProviders.Count == 0)
            return 0;
        if (_insideSlotBonus)
            return 0;

        _insideSlotBonus = true;
        try
        {
            int sum = 0;
            foreach (Func<Player, int> provider in SlotBonusProviders)
            {
                try
                {
                    sum += provider(player);
                }
                catch (Exception e)
                {
                    MainFile.Logger.Warn($"[{MainFile.ModId}] 香料槽位 provider 异常（按 0 计）: {e.Message}");
                }
            }

            return Math.Clamp(sum, 0, SpiceLoadout.HardMaxSlots - SpiceLoadout.MaxSlots);
        }
        finally
        {
            _insideSlotBonus = false;
        }
    }

    // ============ Boss 药材同时装备上限 ============

    /// <summary>注册 Boss 药材上限 provider（返回值 = 在默认 1 件之外额外允许的件数）。</summary>
    public static void RegisterBossEquipCapProvider(Func<Player, int> provider)
    {
        if (provider != null)
            BossCapProviders.Add(provider);
    }

    /// <summary>当前玩家允许同时装备的 Boss 药材件数（默认 1）。</summary>
    public static int GetBossEquipCap(Player? player)
    {
        if (player == null || BossCapProviders.Count == 0)
            return 1;

        int extra = 0;
        foreach (Func<Player, int> provider in BossCapProviders)
        {
            try
            {
                extra += provider(player);
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 香料 Boss 上限 provider 异常（按 0 计）: {e.Message}");
            }
        }

        return 1 + Math.Clamp(extra, 0, SpiceLoadout.HardMaxSlots);
    }

    // ============ 活动药材贡献者 ============

    /// <summary>
    /// 注册「额外生效药材」贡献者。参数：玩家、香囊实际槽数、香囊档位；返回要追加的条目。
    /// 条目应使用 <c>SkipEquipGate = true</c>（这类条目不在装备表里，不应受卸下校验拦截）。
    /// </summary>
    public static void RegisterActiveSpiceContributor(
        Func<Player, int, SachetGrade, IEnumerable<SpiceLoadout.ActiveSpice>> contributor)
    {
        if (contributor != null)
            ActiveContributors.Add(contributor);
    }

    /// <summary>收集所有贡献者返回的条目（逐贡献者隔离异常，结果按注册顺序）。</summary>
    internal static List<SpiceLoadout.ActiveSpice> CollectActiveContributions(
        Player player, int slotCount, SachetGrade grade)
    {
        List<SpiceLoadout.ActiveSpice> list = new();
        foreach (Func<Player, int, SachetGrade, IEnumerable<SpiceLoadout.ActiveSpice>> contributor
                 in ActiveContributors)
        {
            try
            {
                IEnumerable<SpiceLoadout.ActiveSpice>? extra = contributor(player, slotCount, grade);
                if (extra == null)
                    continue;
                foreach (SpiceLoadout.ActiveSpice entry in extra)
                {
                    if (entry.Model != null)
                        list.Add(entry);
                }
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] 香料活动贡献者异常（本贡献者本次跳过）: {e.Message}");
            }
        }

        return list;
    }

    // ============ 免费调香次数 ============

    /// <summary>给玩家增加 count 次免费调香（玩家级计数器，随存档/联机同步）。</summary>
    public static void GrantFreeBlends(Player player, int count)
    {
        if (count <= 0)
            return;

        SpiceLoadout loadout = SpiceLoadout.Get(player);
        int next = SpiceLoadout.GetFreeBlends(player) + count;
        loadout.Counters[SpiceLoadout.FreeBlendsKey] = next;
        MainFile.Logger.Info(
            $"[{MainFile.ModId}][spice-interop] grant-free-blends netId={player.NetId} +{count} -> {next}");
    }
}
