using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 「寻觅」真正干活的地方：**在卡牌奖励生成时，往奖励列表里追加几张其他颜色的牌**。
///
/// ## 为什么挂在 `Hook.TryModifyCardRewardOptions` 上（而不是让 power 覆写它）
/// 那个钩子只遍历 **run 级**监听者（`runState.IterateHookListeners(null)` = 牌组原牌 + 遗物 +
/// 药水 + 修饰符 + run 级订阅者），**power 不在名单里**；而且奖励生成时战斗早已结束、
/// power 已经被 `Player.AfterCombatEnd()` 清掉了。所以走"power 临终登记 → 这里读账本"这条路。
///
/// ## 为什么"追加"而不是"替换"
/// 本体的「吃不完的糖」（`LastingCandy`）就是这么干的：`cardRewardOptions.Add(...)`。
/// 奖励界面按列表长度动态排布，多一张自动居中 —— 玩家看到的就是**同一个界面上 4 张（或 5 张）**，
/// 而不是另开一条奖励。这正是设计稿要的效果。
///
/// ## 为什么是 **Prefix**（2026-10-22 玩家报「菲涅耳透镜不显示附魔」后改）
/// `Hook.TryModifyCardRewardOptions` 的方法体就是"依次跑全体监听者的 Early / Late 两轮"。
/// 原来挂在 **Postfix**（两轮之后）→ 额外牌对**所有奖励修改钩子都是隐形的**：
/// 菲涅耳透镜（Late 轮里给奖励附魔）看不到它 ⇒ 预览不显示附魔，但拾取时
/// `TryModifyCardBeingAddedToDeck` 照样附魔 ⇒ "预览白板、入手有附魔"；羽翼护符同理选不到它。
/// 现在改成 **Prefix**：额外牌在监听者开跑**之前**就进列表，透镜/护符都当它是普通奖励牌 ✓。
/// 递归风险由"先消费账本、再生成"堵死（账本清空后本钩子不会再进当次调用）。
///
/// ## 三条自我约束
///  1. **只加在战斗奖励上**（`CardCreationSource.Encounter`）——商店/事件/捏奥的选牌不该被加码；
///  2. **先判来源、再消费账本** —— 否则一次非战斗的选牌会把待发额度白白吃掉；
///  3. **整段 try/catch** —— 这是个 Harmony postfix，抛异常会把奖励界面卡住（软锁），
///     宁可少给一张牌也不能炸。
///
/// 额外牌的稀有度沿用**本场奖励原本的掷点口径**（`creationOptions.RarityOdds`），只是换了颜色池。
/// 生成时带 `NoModifyHooks` 防止再次触发本钩子（账本已消费，双保险）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.TryModifyCardRewardOptions))]
internal static class SeekRewardPatch
{
    [HarmonyPrefix]
    private static void Prefix(
        Player player,
        List<CardCreationResult> cardRewardOptions,
        CardCreationOptions creationOptions)
    {
        try
        {
            //① 只认战斗奖励；先判来源再消费，别把额度浪费在别处的选牌上。
            if (creationOptions.Source != CardCreationSource.Encounter) return;

            int pending = SeekRewards.Consume(player);
            if (pending <= 0) return;

            //② 候选池 = 其他颜色（角色池去掉自己那一池；无色/事件池天然不在角色池里）。
            //   ⚠️ 本方法是 Prefix：此时 `cardRewardOptions` 已经是本体生成的初始列表，
            //      我们往它里面"补齐"额外张数，后续监听者（菲涅耳透镜/羽翼护符…）照常处理它们。
            List<CardPoolModel> pools = player.UnlockState.CharacterCardPools
                .Where(cardPool => cardPool != player.Character.CardPool)
                .ToList();

            if (pools.Count == 0)
            {
                //只解锁了盗贼一个角色时会出现。宁可少给牌，也不弹异常。
                MainFile.Logger.Warn($"[{MainFile.ModId}] 寻觅找不到其他颜色的候选池，本次奖励不加牌。");
                return;
            }

            //③ 照遗物「吃不完的糖」的写法：自建一套创建选项，再整批造出来追加到奖励里。
            //⚠️ 用**卡池版**构造函数：0.107 同时有"卡池版"和"散卡版"两个 ctor，
            //   而 0.111 把散卡版**删掉了** —— 只有卡池版两版本通吃（所以这里不需要 #if BETA）。
            //⚠️ 必须写全 `new CardCreationOptions(...)`：目标类型推断**不会**穿透后面的
            //   `.WithFlags(...)` 成员访问，写成目标类型化的 `new(...)` 会报 CS8754。
            CardCreationOptions seekOptions = new CardCreationOptions(
                pools,
                CardCreationSource.Other,
                creationOptions.RarityOdds,
                //④ 第四参是"池内过滤"（`GetPossibleCards` 里 `where CardPoolFilter == null || CardPoolFilter(c)`）——
                //   正好用来挂盗贼"拿得到也打得出来"的判据（要花辉星/要奥斯提/奇巧/点名几张都挡掉）。
                //   不挂的话这张额外奖励会开出盗贼根本打不出的牌。
                new SeekCardFilter(player).Accept).WithFlags(
                    CardCreationFlags.NoModifyHooks | CardCreationFlags.NoCardPoolModifications);

            foreach (CardCreationResult result in CardFactory.CreateForReward(player, pending, seekOptions))
            {
                if (result is not null) cardRewardOptions.Add(result);
            }
        }
        catch (Exception e)
        {
            //奖励界面绝不能因为这里出错而卡住。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 寻觅追加奖励失败（本次奖励不加牌）: {e.Message}");
        }
    }
}

internal sealed class SeekCardFilter(Player owner)
{
    public bool Accept(CardModel card) => CardUsability.IsUsableByThief(card, owner);
}

// 寻觅由原版工厂合并多个角色池后按稀有度抽取，仅排序带寻觅过滤器的候选。
[HarmonyPatch(typeof(CardCreationOptions), nameof(CardCreationOptions.GetPossibleCards))]
internal static class SeekCandidateOrderPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardCreationOptions __instance, ref IEnumerable<CardModel> __result)
    {
        if (__instance.CardPoolFilter?.Target is SeekCardFilter)
            __result = MedievalCardPool.InStableOrder(__result);
    }
}
