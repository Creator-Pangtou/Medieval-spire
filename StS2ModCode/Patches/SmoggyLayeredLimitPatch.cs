using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 让本体「烟雾弥漫」（SmoggyPower）真正按层数生效。
///
/// 本体是 <c>StackType.Single</c>，旧实现打出任意一张技能牌后就把其余技能全挂 Smog，
/// 即“每回合只能打 1 张技能”，层数只是显示。药材「罐装活雾」需要 2 层=每回合可打 2 张技能，
/// 因此这里给 power 实例加一个本回合技能计数：
///   · 第 1..(Amount-1) 张技能：跳过原版挂 Smog，允许继续打；
///   · 第 Amount 张技能：走原版，把其余技能挂 Smog；
///   · 回合结束（属于 owner 的 side turn end）清零。
/// Amount=1 时第一次技能就满足 count≥Amount，行为与原版逐字一致（活雾不受影响）。
/// </summary>
internal static class SmoggyLayeredState
{
    internal sealed class State
    {
        public int SkillPlays;

        public State()
        {
        }
    }

    private static readonly ConditionalWeakTable<SmoggyPower, State> States = new();

    public static State Get(SmoggyPower power) => States.GetOrCreateValue(power);

    public static void Reset(SmoggyPower power) => States.Remove(power);
}

[HarmonyPatch(typeof(SmoggyPower), nameof(SmoggyPower.AfterCardPlayed))]
internal static class SmoggyLayeredAfterCardPlayedPatch
{
    [HarmonyPrefix]
    private static bool Prefix(SmoggyPower __instance, CardPlay cardPlay, ref Task __result)
    {
        try
        {
            if (__instance.Owner == null)
                return true;
            if (cardPlay.Card.Owner?.Creature != __instance.Owner)
                return true;
            if (cardPlay.Card.Type != CardType.Skill)
                return true;

            SmoggyLayeredState.State state = SmoggyLayeredState.Get(__instance);
            state.SkillPlays++;
            if (state.SkillPlays < __instance.Amount)
            {
                //还没到本回合上限：不挂 Smog，允许继续打技能牌。
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 烟雾弥漫层数补丁（出牌）失败: {e.Message}");
            return true;
        }
    }
}

[HarmonyPatch(typeof(SmoggyPower), nameof(SmoggyPower.AfterCardEnteredCombat))]
internal static class SmoggyLayeredAfterCardEnteredPatch
{
    [HarmonyPrefix]
    private static bool Prefix(SmoggyPower __instance, CardModel card, ref Task __result)
    {
        try
        {
            if (__instance.Owner?.Player == null)
                return true;
            if (card.Owner != __instance.Owner.Player)
                return true;
            if (card.Type != CardType.Skill || card.Affliction != null)
                return true;

            if (SmoggyLayeredState.Get(__instance).SkillPlays < __instance.Amount)
            {
                //本回合还有剩余技能额度：新进入战斗的技能牌不挂 Smog。
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 烟雾弥漫层数补丁（入场）失败: {e.Message}");
            return true;
        }
    }
}

[HarmonyPatch(typeof(SmoggyPower), nameof(SmoggyPower.AfterSideTurnEnd))]
internal static class SmoggyLayeredResetPatch
{
    [HarmonyPostfix]
    private static void Postfix(SmoggyPower __instance, IEnumerable<Creature> participants)
    {
        try
        {
            if (__instance.Owner != null && participants.Contains(__instance.Owner))
                SmoggyLayeredState.Reset(__instance);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 烟雾弥漫层数补丁（回合结束）失败: {e.Message}");
        }
    }
}

/// <summary>
/// 烟雾弥漫叠到 2 层以上时把显示口径改成 Counter，让战斗中的 buff 图标标出层数。
/// 本体是 Single（不显示数字），只有药材「罐装活雾」会把层数叠到 2；
/// Amount==1 时仍返回原版 Single，活雾的显示不受影响。
/// </summary>
[HarmonyPatch(typeof(SmoggyPower), nameof(SmoggyPower.StackType), MethodType.Getter)]
internal static class SmoggyLayeredStackTypePatch
{
    [HarmonyPostfix]
    private static void Postfix(SmoggyPower __instance, ref PowerStackType __result)
    {
        try
        {
            if (__instance.Amount > 1)
                __result = PowerStackType.Counter;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 烟雾弥漫层数显示补丁失败: {e.Message}");
        }
    }
}
