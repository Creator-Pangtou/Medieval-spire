using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Random;

namespace StS2Mod.StS2ModCode.Extensions;

/// <summary>药水获取辅助：候选池构建 / 随机药水 / 指定池抽取 / 找空槽入包（供批量制药、炼化等卡复用）。</summary>
public static class PotionHelper
{
    /// <summary>
    /// 战斗内可生成的药水候选池 = 角色药水池 + 共享池，并滤掉战斗中不可生成的（治疗类等）。
    /// 口径照抄引擎 PotionFactory.GetPotionOptions——但它在 0.107 是 (player, blacklist)、0.111 只剩 (player)，
    /// 两棵树要编同一份代码，所以这里自己拼；将来引擎再改也只需动这一处。
    /// </summary>
    public static IEnumerable<PotionModel> GetCombatPotionOptions(Player player)
    {
        return player.Character.PotionPool.GetUnlockedPotions(player.UnlockState)
            .Concat(ModelDb.PotionPool<SharedPotionPool>().GetUnlockedPotions(player.UnlockState))
            .Where(p => p.CanBeGeneratedInCombat);
    }

    /// <summary>
    /// 生成 1 瓶随机药水并放入玩家第一个空药水槽。
    /// 药水槽已满时不获得任何东西，返回 false。
    /// </summary>
    public static async Task<bool> GiveRandomPotion(Player player, Rng rng)
    {
        if (FindEmptySlot(player) is not { } slotIndex) return false;

        //随机药水来自角色池 + 共享池（本模组池为空，走共享池兜底，不会抛空）。
        //注意：CreateRandomPotionInCombat 返回 canonical 模板，必须 ToMutable 才能入包
        //（否则 TryToProcure 抛 CanonicalModelException，如原版 Alchemize 的用法）。
        PotionModel potion = PotionFactory.CreateRandomPotionInCombat(player, rng, []).ToMutable();
        await PotionCmd.TryToProcure(potion, player, slotIndex);
        return true;
    }

    /// <summary>
    /// 从候选池里抽 1 瓶放进第一个空药水槽，并把抽中的那瓶从池里移除——
    /// 同一张牌连续抽取不会开出重复药水（与引擎 PotionFactory.CreateRandomPotion 同口径）。
    /// 药水槽已满或池已空时返回 false（池空不抛异常，调用方直接收尾）。
    /// </summary>
    public static async Task<bool> GivePotionFromPool(Player player, List<PotionModel> pool, Rng rng)
    {
        if (pool.Count == 0) return false;
        if (FindEmptySlot(player) is not { } slotIndex) return false;
        if (rng.NextItem(pool) is not { } canonical) return false;

        PotionModel potion = canonical.ToMutable();
        pool.Remove(canonical);
        await PotionCmd.TryToProcure(potion, player, slotIndex);
        return true;
    }

    /// <summary>第一个空药水槽下标；全满返回 null。</summary>
    private static int? FindEmptySlot(Player player)
    {
        for (int i = 0; i < player.MaxPotionCount; i++)
        {
            if (player.GetPotionAtSlotIndex(i) is null) return i;
        }

        return null;
    }
}
