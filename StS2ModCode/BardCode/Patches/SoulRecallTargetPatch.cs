using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 让「挽魂」能**选中已经死亡的队友**（2026-10-14 作者要求：只能点头像/立绘上的死者使用）。
///
/// ## 为什么必须打这个补丁
/// 引擎的 `CardModel.IsValidTarget`（第 351790 行起）对**任何**目标都先来一句
/// `if (!target.IsAlive) return false;` —— 目标选择流程（`NTargetManager` 悬停/落点）
/// 正是拿这个方法当唯一判据（第 445347 行：`!_card.CanPlay(...) || !_card.IsValidTarget(target)`）。
/// 药水那边另有一套 UI 层的 `.Where(c => c.IsAlive)`（第 249439 行），**卡牌**这边没有 ——
/// 所以卡牌只改这一处就够。
///
/// ## 只改挽魂这一张卡，判据写死为"玩家 && 已死亡"
/// 于是拖这张牌时：**活着的队友不亮、倒下的队友才亮** —— 与作者要的"只能选已经死亡的队友"一致；
/// 别的卡（包括所有别的选队友卡）一行不受影响（不是挽魂就直接放行原逻辑）。
///
/// ⚠️ 目标本身仍是引擎的常规拖放（点或拖到那具倒在场上的立绘），所以多人下这次选择
/// 走的是引擎自己的目标同步，不需要我们做任何额外的网络处理。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.IsValidTarget))]
internal static class SoulRecallTargetPatch
{
    /// <summary>true = 走原逻辑；false = 我们接管（只有挽魂会接管）。</summary>
    [HarmonyPrefix]
    private static bool Prefix(CardModel __instance, Creature? target, ref bool __result)
    {
        if (__instance is not SoulRecall) return true;

        __result = target is { IsPlayer: true, IsDead: true };
        return false;
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// 第二道闸：**UI 侧的目标高亮**（2026-10-14 玩家复现"锁不到死者"）
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// 拖拽选目标期间的"当前卡牌"。
///
/// 为什么需要它：<c>NTargetManager</c> 不知道**是哪张牌**在选目标 ——
/// 卡牌拖拽那条链给 <c>StartTargeting</c> 传的 <c>nodeFilter</c> 是 **null**
/// （本体 `NMouseCardPlay.SingleCreatureTargeting` 第 312324 行），
/// 而闸门 <c>AllowedToTargetCreature</c> 只认 `_validTargetsType`。所以只能自己记。
///
/// 写：两条拖拽入口的前缀（鼠标/触屏、手柄各一条）。
/// 清：`NTargetManager.FinishTargeting` 的前缀 —— 这样"其它系统"（药水、休息处选项、
///      别的模组）开目标时读到的一定是 null，闸门行为与改前完全一致。
/// </summary>
internal static class SoulRecallTargetingState
{
    /// <summary>正在被瞄准的那张牌；null = 当前不是卡牌在选目标。</summary>
    internal static CardModel? AimingCard;

    /// <summary>`NCardPlay.Card` 是 protected → 只能反射取（结果缓存一次）。</summary>
    private static readonly MethodInfo? CardGetter = AccessTools.PropertyGetter(typeof(NCardPlay), "Card");

    internal static void Remember(NCardPlay play)
        => AimingCard = CardGetter?.Invoke(play, null) as CardModel;
}

/// <summary>鼠标/触屏拖拽入口（`NMouseCardPlay.SingleCreatureTargeting(TargetMode, TargetType)`）。</summary>
[HarmonyPatch(typeof(NMouseCardPlay), "SingleCreatureTargeting")]
internal static class SoulRecallMouseAimPatch
{
    [HarmonyPrefix]
    private static void Prefix(NCardPlay __instance) => SoulRecallTargetingState.Remember(__instance);
}

/// <summary>手柄导航入口（`NControllerCardPlay.SingleCreatureTargeting(TargetType)`）。</summary>
[HarmonyPatch(typeof(NControllerCardPlay), "SingleCreatureTargeting")]
internal static class SoulRecallControllerAimPatch
{
    [HarmonyPrefix]
    private static void Prefix(NCardPlay __instance) => SoulRecallTargetingState.Remember(__instance);
}

/// <summary>
/// **让死者能被瞄准**：本体 UI 闸 `NTargetManager.AllowedToTargetNode` 里
/// 对 `AnyPlayer` / `AnyAlly` 都写死了 `creature.IsDead → false`
/// （`AllowedToTargetCreature`，第 320417 行）——我们在 `IsValidTarget` 上的补丁**够不到它**，
/// 所以拖"挽魂"时那具尸体永远不会亮，玩家点不中（2026-10-14 玩家实机复现）。
///
/// 放行条件三道，缺一不可：
///  1. 原判据已经拒绝（`__result == false`）；
///  2. **当前正被瞄准的牌就是「挽魂」**（见 <see cref="SoulRecallTargetingState"/>）；
///  3. 节点是**已死亡的玩家**（活体立绘 `NCreature` 或多人玩家栏 `NMultiplayerPlayerState`）。
///
/// 安全性：放行只影响"能不能高亮"，**不改变能不能打出** —— 打出前引擎还会再问一次
/// `_card.CanPlay(...) || _card.IsValidTarget(target)`（第 445347 行），
/// 而那一道闸我们只对挽魂放宽过（见上面的 <see cref="SoulRecallTargetPatch"/>）。
/// 别的牌即使因为残留状态被高亮，也会在松手时被 `Cancel()` 掉。
/// </summary>
[HarmonyPatch(typeof(NTargetManager), nameof(NTargetManager.AllowedToTargetNode))]
internal static class SoulRecallDeadAllyAllowedPatch
{
    [HarmonyPostfix]
    private static void Postfix(Node node, ref bool __result)
    {
        if (__result) return;
        if (SoulRecallTargetingState.AimingCard is not SoulRecall) return;
        if (!IsDeadPlayerNode(node)) return;

        __result = true;
    }

    private static bool IsDeadPlayerNode(Node node) => node switch
    {
        NCreature { Entity.IsPlayer: true, Entity.IsDead: true } => true,
        NMultiplayerPlayerState { Player.Creature.IsPlayer: true, Player.Creature.IsDead: true } => true,
        _ => false,
    };
}

/// <summary>目标选择收尾时清掉"正在瞄准的牌"（`FinishTargeting` 是 private → 用字符串名挂）。</summary>
[HarmonyPatch(typeof(NTargetManager), "FinishTargeting")]
internal static class SoulRecallAimStateResetPatch
{
    [HarmonyPrefix]
    private static void Prefix() => SoulRecallTargetingState.AimingCard = null;
}

/// <summary>
/// 「挽魂」的 CanPlay 例外：`AnyAlly` 自带「场上没有其他**存活**玩家就不能打」的闸
/// （`UnplayableReason.NoLivingAllies`，判据 `PlayerCreatures.Count(c =&gt; c.IsAlive) &lt;= 1`）——
/// 而「队友已经倒下」恰恰是本卡的**唯一**使用场景，必须放行。
///
/// 只清这一个标志位：别的理由（能量不够、被钩子拦住、牌自带不可打出）照旧拦住。
///
/// ⚠️ 打的是 `CanPlay(out UnplayableReason, out AbstractModel)` 那个重载：
/// `nameof` 对重载方法有歧义、`out` 参数也写不进特性，所以用 `TargetMethod()` 动态解析
/// （照抄「练习」那份 <see cref="PracticeMasteryTextPatch"/> 的写法）。
/// </summary>
[HarmonyPatch]
internal static class SoulRecallCanPlayPatch
{
    private static MethodBase TargetMethod()
        => AccessTools.Method(typeof(CardModel), "CanPlay",
            [typeof(UnplayableReason).MakeByRefType(), typeof(AbstractModel).MakeByRefType()]);

    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref UnplayableReason reason, ref bool __result)
    {
        if (__instance is not SoulRecall) return;
        if (!reason.HasFlag(UnplayableReason.NoLivingAllies)) return;
        if ((reason & ~UnplayableReason.NoLivingAllies) != UnplayableReason.None) return;

        //只剩「没有存活队友」这一条 → 放行（连理由一起清掉，免得 UI 弹「打不出」的气泡）。
        reason = UnplayableReason.None;
        __result = true;
    }
}
