using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Unlocks;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Testing;

/// <summary>
/// 【测试功能】跨池注入的补丁：给**盗贼池**的 `GetUnlockedCards` 追加本局抽到的外来牌。
/// 规则与"怎么无痛删掉"见 <see cref="CrossPoolInjection"/>。
///
/// ## 为什么打在 `CardPoolModel`（基类）而不是 `ThiefCardPool` 上
/// 因为 `GetUnlockedCards` **不是虚方法**，`ThiefCardPool` 并没有"声明"它 ——
/// Harmony 的注解要求目标类型必须是**声明该方法的类**（写继承者上能编译、运行解析不到，
/// 而且 `PatchAll` 会因这一个失败整体中断；本树已改成逐类 try/catch，坏掉的只会有这一个补丁类）。
/// 所以打在基类上，再用 `__instance is ThiefCardPool` 收窄到盗贼池 ——
/// 顺带保证**不会递归**：我们自己在这条补丁里调其他池的 `GetUnlockedCards` 时会被这道判据挡住。
///
/// ## 这是"按池造牌"的唯一汇合点（已核对本体）
///  · 卡牌奖励：`CardCreationOptions.GetPossibleCards(player)` → `CardPools.SelectMany(p => p.GetUnlockedCards(...))`
///    （战斗奖励用 `new CardCreationOptions([player.Character.CardPool], ...)` 构造）；
///  · 商店：`MerchantInventory.PopulateCharacterCardEntries()` 直接调 `Player.Character.CardPool.GetUnlockedCards(...)`。
/// 所以这一处就同时覆盖了作者要求的"卡牌奖励 + 商店"。
///
/// ⚠️ 整个方法体都在 try/catch 里，且失败时**保持原样返回**：测试功能绝不能把奖励/商店打崩。
/// </summary>
[HarmonyPatch(typeof(CardPoolModel), nameof(CardPoolModel.GetUnlockedCards))]
internal static class CrossPoolInjectionPatch
{
    [HarmonyPostfix]
    private static void Postfix(
        CardPoolModel __instance,
        UnlockState unlockState,
        CardMultiplayerConstraint multiplayerConstraint,
        ref IEnumerable<CardModel> __result)
    {
        try
        {
            //只给盗贼池加；别的池原样返回（也顺带挡掉本补丁自己的递归调用）。
            if (__instance is not ThiefCardPool) return;

            //⚠️ **只在「查询者本人就是盗贼」时才注入**（2026-10-17 作者报：瘟疫医生开局开「万花筒」
            //   会开出自己职业的牌）。
            //   本体 KALEIDOSCOPE 的规则是「从**其他角色的卡池**里发奖励」——它拿**接收者**的
            //   `UnlockState` 去查所有别的池（包括盗贼池）；而我们的注入把各角色的牌（含瘟疫医生
            //   自己的）塞进了盗贼池 ⇒ 那些牌对瘟疫医生来说就变成了「别的角色的牌」✗。
            //   判据：`GetUnlockedCards` 不带玩家参数，用 `UnlockState` 反查查询者（与 StealFilter
            //   同一套反查）；同一份 run 状态两端解析结果一致 ⇒ 多人安全、不影响 lockstep 确定性。
            //   查不到归属（开局前 / 图鉴等）时**不注入** —— 保守。
            if (StealFilter.ResolveOwner(unlockState)?.Character?.CardPool is not ThiefCardPool) return;

            //⚠️ **战斗内一律不注入**（2026-10-18 作者报：盗贼打「富足」多人不同步）。
            //   「富足」（beta 涅奥遗物「寻龙尺」的最终形态）与「白噪声」是同一条管线：
            //   `GetUnlockedCards` → `CardFactory.GetDistinctForCombat(..., Rng.CombatCardGeneration)`，
            //   而 `TakeRandom` = `UnstableShuffle(整份列表).Take(n)` —— **对整份候选列表做洗牌**，
            //   所以候选列表相差一张，随机流消耗的步数与抽到的牌就都会不同 → 两端分叉
            //   （与白噪声那次 2676 vs 2674 的形态一致）。
            //   而本注入的设计用途**只有「卡牌奖励 + 商店」**（两者都发生在战斗外，
            //   `EndCombatInternal` 在发奖励前已把 `IsInProgress` 置 false）——
            //   战斗内直接返回 = 这类效果的候选集恢复成 100% 原版，从结构上堵死这一整类分叉。
            if (CombatManager.Instance.IsInProgress) return;

            List<CardModel> extras = CrossPoolInjection.Extras(unlockState, multiplayerConstraint);
            if (extras.Count == 0) return;

            __result = __result.Concat(extras);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】跨池注入补丁异常（本次按未注入处理）: {e.Message}");
        }
    }
}
