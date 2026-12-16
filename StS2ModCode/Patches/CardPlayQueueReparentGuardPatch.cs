using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Actions;   // GameActionState
using MegaCrit.Sts2.Core.GameActions;         // GameAction
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.StS2ModCode;   // MainFile

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 「出牌选完之后把卡面放回出牌堆」这一步的**视觉兜底**——防止卡面永远留在屏幕中间。
///
/// ## 症状与真凶（2026-10-14 玩家日志 godot (2).log 定位）
/// 玩家报"谱写乐章等牌打出后有时一直在屏幕中间，但不影响游戏正常进行"。日志里 6/6 次都长这样：
/// <code>
/// ERROR: Node needs a parent to be reparented.
///   at Godot.Node.Reparent
///   at MegaCrit.Sts2.Core.Nodes.Combat.NCardPlayQueue.ReAddCardAfterPlayerChoice(NCard, GameAction)
///   at NMultiplayerPlayerIntentHandler.BeforeActionReadyToResumeAfterPlayerChoice(...)
/// ERROR: Child is not a child of this node.      ← 上一步失败的连带
/// </code>
/// 即：那张牌**选完回来**要把节点重挂回出牌区，而**落点已经不在场景树里**（Godot 的 reparent
/// 要求新父节点自己有父级）→ 重挂抛错 → 卡面就停在"出牌时居中展示"的位置不动了（纯视觉，结算照常）。
/// 触发环境是**联机 + 一堆包住选择/出牌管线的模组**（日志里那场 CoopDesyncContinue 自己抛了
/// `choice-context-selection-options-mismatch`、还记到 32+ 次校验和差异；同栈还有 RitsuLib /
/// RandomForeseer / RegentFX）——**异常栈里没有本模组的任何一帧**，本体卡「丰饶」也踩到同一个守卫。
/// 但**最常走"选择 → 恢复 → 重挂"这条路的卡**是本模组的「模仿大师」（三选一后再自动打出一张），
/// 所以本模组加一道兜底最合适。
///
/// ## 兜底做什么（只管一种情形）
/// 落点（`PlayContainer` 或出牌队列自己）**已经离开场景树**时：不再走原方法（那必定抛 Godot 错误），
/// 改成把这张卡面**藏起来**（`Visible = false`）。正常情形一行不碰 —— 原逻辑照旧。
///
/// ⚠️ **不要改成 QueueFree**：`NCard` 是会被复用的活节点（手牌/牌堆/出牌区之间来回 reparent），
/// 释放它会让后续这张牌在任何位置都画不出来。
///
/// ⚠️ 参数用**位置绑定**（`__0`/`__1`）：Harmony 按名字绑定，名字猜错是运行时才炸的错。
/// </summary>
[HarmonyPatch(typeof(NCardPlayQueue), nameof(NCardPlayQueue.ReAddCardAfterPlayerChoice))]
internal static class CardPlayQueueReparentGuardPatch
{
    /// <summary>true = 走原方法；false = 我们接管（原方法必抛错的那种情形）。</summary>
    [HarmonyPrefix]
    private static bool Prefix(NCardPlayQueue __instance, NCard? __0, GameAction? __1)
    {
        try
        {
            //拿不到参数：理论到不了；真到了也别拦着原逻辑。
            if (__0 is null || __1 is null) return true;

            //卡面自己都不在树里 → 它本来就不可见，没什么可收拾的，跳过原逻辑即可。
            if (!__0.IsInsideTree()) return false;

            //原方法按"动作是否还在执行"选落点，这里用同一判据取那个落点。
            Godot.Node? target = __1.State == GameActionState.Executing
                ? NCombatRoom.Instance?.Ui?.PlayContainer
                : __instance;

            //正常情形：落点在树里 → 原逻辑（动画回出牌堆）。
            if (target is not null && target.IsInsideTree()) return true;

            //落点已经离开场景树（房间正在重建/转场）：原逻辑必抛 "Node needs a parent to be reparented."
            //并把卡面留在中间 —— 这里只把卡面收起来。
            __0.Visible = false;
            return false;
        }
        catch (Exception e)
        {
            //兜底补丁自己出错绝不能连累正常出牌：记一笔、放行原逻辑。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 出牌队列重挂兜底异常（放行原逻辑）: {e.Message}");
            return true;
        }
    }
}
