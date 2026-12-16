using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;                    // LocalContext
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.CommonUi;             // NGlobalUi
using MegaCrit.Sts2.Core.Nodes.TopBar;               // NTopBar / NTopBarButton
using MegaCrit.Sts2.Core.Runs;                       // RunState
using StS2Mod.ThiefCode.Character;                   // Thief
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Testing;

/// <summary>
/// 【测试功能】把「本局卡池」按钮插进顶边栏、**紧挨本体的牌组按钮**。
/// 挂 `NGlobalUi.Initialize`（每局恰好一次、晚于顶栏子控件的 `_Ready`，run 退出随整棵树销毁）。
///
/// ## ⚠️ 不能直接往"牌组按钮的父节点"里塞（2026-10-08 实机踩到）
/// 本体顶栏场景里牌组按钮**外面还包着一层容器**（从 pck 里读出来的真实结构）：
/// <code>
/// RightAlignedStuff (HBoxContainer)
///   ├─ SaveIndicator / Padding / TimerContainer
///   ├─ Map              ← 地图按钮直接挂在盒子里
///   ├─ DeckContainer    ← MarginContainer（带 8/4 的边距）
///   │    └─ Deck        ← 牌组按钮在**这一层**里
///   └─ PauseButton
/// </code>
/// 第一版就是直接 `deck.GetParent()` 拿到的 `DeckContainer` 往里塞 → 按钮落进那个 MarginContainer，
/// 和牌组按钮抢同一块位置，**正好把牌组按钮盖住**（作者实机反馈："卡池把牌组覆盖掉了"）。
///
/// 所以现在的做法：**从牌组按钮往上找第一个 `BoxContainer`**（= `RightAlignedStuff`），
/// 插在"那个盒子里装着牌组的那个孩子"（= `DeckContainer`）**当前的索引上** ——
/// 新按钮占住那个位置、牌组被挤到后一格：于是新按钮落在**牌组的左边**，
/// 而牌组本身仍在**原版的位置**（作者 2026-10-08 定稿：别动原版按钮的摆位）。
/// 盒子自己会重排，任何窗口比例都跟着走。
///
/// 只在本局玩家是**盗贼**时挂（照香料按钮的角色专属判定）。
/// ⚠️ 与 <see cref="CrossPoolInjection"/> 同属一块【测试功能】，删除 `ThiefCode/Testing/` 即彻底移除。
/// </summary>
[HarmonyPatch(typeof(NGlobalUi), "Initialize")]
internal static class TopBarPoolViewAttach
{
    [HarmonyPostfix]
    private static void Attach(NGlobalUi __instance, RunState runState)
    {
        try
        {
            Player? me = LocalContext.GetMe(runState);
            if (me is null) return;

            //盗贼专属入口（与香料包按钮只给瘟疫医生同理）。
            if (me.Character is not Thief) return;

            if (__instance.TopBar?.Deck is not { } deck) return;

            if (FindBoxHost(deck) is not { } host)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】本局卡池按钮：顶栏里找不到承载牌组按钮的盒子，跳过挂载。");
                return;
            }

            //⚠️ 尺寸由按钮自己在构造函数里定（从克隆来的图标取 72×72）——
            //   这里**不要**再覆盖一次：牌组按钮自己的 `CustomMinimumSize` 是 `(72, 0)`，
            //   照抄会得到一个 0 高的按钮（看不见也点不到）。
            TopBarPoolViewButton button = new(me, deck);

            BoxContainer box = host.box;
            box.AddChild(button);
            //⚠️ 移到**牌组容器当前的索引**上（不是 +1）：新按钮占住这个位置，牌组被挤到后面一格
            //   —— 于是按钮落在**牌组左边**，牌组自己仍在原版的位置（作者 2026-10-08 明确要求）。
            box.MoveChild(button, Mathf.Clamp(host.after.GetIndex(), 0, box.GetChildCount() - 1));

            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 【测试】本局卡池按钮已挂在牌组左侧（parent={box.Name} idx={button.GetIndex()} size={button.Size}）");
        }
        catch (System.Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】本局卡池按钮挂载失败（该功能没有入口）: {e.Message}");
        }
    }

    /// <summary>
    /// 从 <paramref name="node"/> 往上找第一个 `BoxContainer`，
    /// 以及"该插在它后面"的那个直接孩子（即题目里装着 <paramref name="node"/> 的那一层）。
    /// </summary>
    private static (BoxContainer box, Control after)? FindBoxHost(Control node)
    {
        Control after = node;

        for (Control? cursor = node.GetParent() as Control;
             cursor is not null;
             cursor = cursor.GetParent() as Control)
        {
            if (cursor is BoxContainer box) return (box, after);
            after = cursor;   // 往上走一层：插入点变成"当前这一层"
        }

        return null;
    }
}
