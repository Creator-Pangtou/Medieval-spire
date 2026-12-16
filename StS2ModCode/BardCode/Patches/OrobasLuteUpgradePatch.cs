using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using StS2Mod.BardCode.Relics;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 让「欧洛巴斯的触碰」（本体的先古遗物）能把**鲁特琴升级成古琴**。
///
/// 本体那件遗物的效果是"把初始遗物替换成对应的强化版"，但它的映射表是**写死的**：
///
/// <code>
/// private static Dictionary&lt;ModelId, RelicModel&gt; RefinementUpgrades =&gt; new()
/// {
///     { 燃烧之血, 黑血 }, { 蛇之戒, 龙之戒 }, { 神授王权, 神授天命 }, …
/// };
/// </code>
///
/// <c>GetUpgradedStarterRelic</c> 查不到就返回通用的 <c>Circlet</c> 兜底——
/// 吟游诗人的鲁特琴不在表里，所以玩家拿到那件先古遗物时只会得到一个 Circlet，
/// 根本见不到古琴。
///
/// 修法：给这个属性的 getter 挂后置补丁，往返回的字典里补一条「鲁特琴 → 古琴」。
/// 该属性每次访问都现构造一个新字典（`=> new Dictionary<...>`），所以补丁加进去的条目
/// 不会被缓存或污染到别人——每次都是干净的新表 + 我们这一条。
///
/// ⚠️ 名字里带 "get_"：Harmony 按方法名找属性访问器，直接用属性名是找不到的。
/// </summary>
[HarmonyPatch(typeof(TouchOfOrobas), "get_RefinementUpgrades")]
internal static class OrobasLuteUpgradePatch
{
    [HarmonyPostfix]
    private static void Postfix(ref Dictionary<ModelId, RelicModel> __result)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.BardEntry)) return;
        //ModelDb.Relic<T>() 取的是**原型实例**（本体那几条映射也是这么写的），
        //不要传 mutable 实例进去。
        __result[ModelDb.Relic<Lute>().Id] = ModelDb.Relic<Guqin>();
    }
}
