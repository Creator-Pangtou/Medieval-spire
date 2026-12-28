using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Events;
using StS2Mod.BardCode.Character;
using StS2Mod.PaladinCode.Character;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 色彩哲学家（ColorfulPhilosophers）事件加入本模组的角色卡池选项：瘟疫医生、吟游诗人、盗贼、圣骑士、学者。
///
/// 原版 CardPoolColorOrder 硬编码原版 5 角色池（Necrobinder/Ironclad/Regent/Silent/Defect），
/// 其他角色游玩时永远无法获得本模组的卡牌。本补丁把本模组的池追加进该列表——
/// 原版 GenerateInitialOptions 的自然逻辑接管：非该角色 + 池已解锁才显示、
/// 随机保留 ≤3 个选项（模组池有概率出现）。
///
/// 选项文案的键是**运行时推导**的：事件用
/// "COLORFUL_PHILOSOPHERS.pages.INITIAL.options." + EnergyColorName 大写 去 events 表里查。
/// 本池的 EnergyColorName 是 BaseLib 的 `分类∴条目` 形式（∴ 是自定义能量图标的触发条件），
/// 分类/条目由 ModelDb 从类名推导 → "CARD_POOL∴STS2MOD-PLAGUE_DOCTOR_CARD_POOL"、
/// "CARD_POOL∴STS2MOD-BARD_CARD_POOL"（前缀 = 命名空间首段大写 + '-'，即 STS2MOD-）。
///
/// 选项 title 是**该池的颜色词**（原版 5 个就是对应角色的色名：红/绿/蓝/粉/橙）：
/// 瘟疫医生 #1DD9AF → 「青色」，吟游诗人卡背 #D9B779 → 「米色」，学者 → 「紫色」。
/// 要改颜色词只动 events 表的 .title，代码不用改。
///
/// 顺带记（2026-09-25 全本体扫过一遍）：**原版只有这一处硬编码角色卡池列表**。
/// 其他「也能拿到别的颜色的牌」的效果——棱彩宝石（PrismaticGem.ModifyCardRewardCreationOptions）、
/// 万花筒（Kaleidoscope）、卡牌「飞溅」（Splash）——全都走 `UnlockState.CharacterCardPools`，
/// 而它 = `ModelDb.AllCharacters` 减去 Epoch 未解锁的**原版**角色：自定义角色不受 Epoch 门控，
/// 自动在内。所以那些地方**不需要也没法打补丁**，模组卡自动生效。
///
/// **这个键一旦对不上，事件就会卡死**：EventModel.GetOptionTitle/GetOptionDescription 查不到键
/// 会返回 null，EventOption 的构造函数拿它去 CharacterModel.AddDetailsTo → NullReferenceException
/// → 事件状态永远设不上 → 事件房间一个选项都没有（v1.1.7 及更早正是这个后果：键里把 CARD_POOL
/// 写成 CARDPOOL、条目少写 _CARD_POOL）。所以这里**先验证键存在再追加**：验证不过就跳过该池，
/// 宁可不出现这个选项，也不能锁死存档。
/// </summary>
[HarmonyPatch(typeof(ColorfulPhilosophers), "get_CardPoolColorOrder")]
internal static class ColorfulPhilosophersPatch
{
    private const string _optionKeyPrefix = "COLORFUL_PHILOSOPHERS.pages.INITIAL.options.";
    private const string _eventLocTable = "events";

    /// <summary>本模组追加进事件的卡池，附中文名供告警用。</summary>
    /// <remarks>
    /// 用 lambda 延迟取池：静态字段初始化早于 ModelDb 就绪，直接写 <c>ModelDb.CardPool&lt;T&gt;()</c>
    /// 会在类型加载期炸掉。
    /// </remarks>
    private static readonly (string Label, string Entry, Func<CardPoolModel> Resolve)[] _modPools =
    {
        ("瘟疫医生", CharacterToggles.PlagueDoctorEntry, () => ModelDb.CardPool<PlagueDoctorCardPool>()),
        ("吟游诗人", CharacterToggles.BardEntry, () => ModelDb.CardPool<BardCardPool>()),
        ("盗贼", CharacterToggles.ThiefEntry, () => ModelDb.CardPool<ThiefCardPool>()),
        ("圣骑士", CharacterToggles.PaladinEntry, () => ModelDb.CardPool<PaladinCardPool>()),
        ("驯兽师", CharacterToggles.TrainerEntry, () => ModelDb.CardPool<TrainerMod.Content.TrainerCardPool>()),
        ("学者", CharacterToggles.ScholarEntry, () => ModelDb.CardPool<ScholarCardPool>()),
    };

    [HarmonyPostfix]
    private static void AddModCardPools(ref IEnumerable<CardPoolModel> __result)
    {
        foreach ((string label, string entry, Func<CardPoolModel> resolve) in _modPools)
        {
            //角色被关闭后其卡池不在 ModelDb 里；直接用 ModelDb.CardPool<T>() 会抛，
            //先按开关跳过，避免每次事件都打一条"校验异常"。
            if (!CharacterToggles.IsEnabled(entry)) continue;

            CardPoolModel pool;
            try
            {
                pool = resolve();
                if (!HasOptionLoc(pool))
                {
                    GD.PushWarning("[StS2Mod] 色彩哲学家：跳过" + label + "卡池选项——本地化键缺失（" + _eventLocTable
                                   + " 表的 \"" + OptionKey(pool) + ".title\"/\".description\"）");
                    continue;
                }
            }
            catch (Exception e)
            {
                //校验本身不稳（表未加载、LocManager 未就绪等）→ 同样跳过，别把事件拖垮。
                GD.PushWarning("[StS2Mod] 色彩哲学家：跳过" + label + "卡池选项——校验本地化键时异常：" + e.Message);
                continue;
            }

            __result = __result.Append(pool);
        }
    }

    /// <summary>事件会去查的选项键前缀（与 GenerateInitialOptions 的拼法保持一致）。</summary>
    private static string OptionKey(CardPoolModel pool) =>
        _optionKeyPrefix + pool.EnergyColorName.ToUpperInvariant();

    /// <summary>该池的选项文案（title 与 description）在 events 表里是否都能查到。</summary>
    private static bool HasOptionLoc(CardPoolModel pool)
    {
        string key = OptionKey(pool);
        return LocString.Exists(_eventLocTable, key + ".title")
            && LocString.Exists(_eventLocTable, key + ".description");
    }
}
