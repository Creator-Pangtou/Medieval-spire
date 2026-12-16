using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using StS2Mod.BardCode.Cards;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 让先古遗物「古老牙齿」（ArchaicTooth）能把**和弦变形为琶音**。
///
/// 本体那件遗物的效果是"把初始牌换成对应的先古强化版"，但和欧洛巴斯的触碰一样，
/// 映射表是**写死的**：
///
/// <code>
/// private static Dictionary&lt;ModelId, CardModel&gt; TranscendenceUpgrades =&gt; new()
/// {
///     { 打击, … }, { 防御, … }, …
/// };
/// </code>
///
/// 吟游诗人的和弦不在表里，玩家拿到那件遗物时它不会被换掉。
/// 修法：给这个属性的 getter 挂后置补丁，往返回的字典里补一条「和弦 → 琶音」。
/// 该属性每次访问都现构造一个新字典，所以补丁加进去的条目不会被缓存或污染到别人。
///
/// ⚠️ 名字里带 "get_"：Harmony 按方法名找属性访问器，直接用属性名是找不到的
/// （同目录的 OrobasLuteUpgradePatch 也是这个写法）。
/// </summary>
[HarmonyPatch(typeof(ArchaicTooth), "get_TranscendenceUpgrades")]
internal static class ArchaicToothChordPatch
{
    [HarmonyPostfix]
    private static void Postfix(ref Dictionary<ModelId, CardModel> __result)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.BardEntry)) return;
        //ModelDb.Card<T>() 取的是**原型实例**（本体那几条映射也是这么写的），
        //不要传 mutable 实例进去。
        __result[ModelDb.GetId<Chord>()] = ModelDb.Card<Arpeggio>();
    }
}
