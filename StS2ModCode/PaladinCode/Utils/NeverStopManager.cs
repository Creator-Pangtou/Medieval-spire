using System.Collections.Concurrent;
using MegaCrit.Sts2.Core.Entities.Players;

namespace StS2Mod.PaladinCode.Utils;

/// <summary>
/// 「永不停歇」的休息处触发标记。
///
/// 它只在正常休息处选择「休息」回血时移除；但 <c>Hook.AfterRestSiteHeal</c>
/// 也会被 Mend（治疗队友）等休息处治疗调用，光靠 <c>isMimicked</c> 区分不了。
/// <see cref="Patches.NeverStopRestHealPatch"/> 在正常 Rest 的调用链里按玩家置位，
/// 卡牌的 AfterRestSiteHeal 只在该标记下移除。
/// </summary>
public static class NeverStopManager
{
    // 按玩家记录正常「休息」回血的嵌套深度：Mend 治疗别人时不能误触发对方移除。
    private static readonly ConcurrentDictionary<Player, int> _normalRestHealDepth = [];

    public static bool IsNormalRestHeal(Player player)
        => _normalRestHealDepth.TryGetValue(player, out int depth) && depth > 0;

    public static void BeginNormalRestHeal(Player player)
        => _normalRestHealDepth.AddOrUpdate(player, 1, (_, depth) => depth + 1);

    public static void EndNormalRestHeal(Player player)
        => _normalRestHealDepth.AddOrUpdate(player, 0, (_, depth) => depth - 1);
}
