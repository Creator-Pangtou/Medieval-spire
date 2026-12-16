using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 卡牌奖励**张数过多时自动转两行**（超过 <see cref="MaxPerRow"/> 张才介入，常规 3~5 张完全不动）。
///
/// ## 为什么需要
/// 本体的奖励界面是"以屏幕中心为准、每张间隔 350px **一字排开**"
/// （`NCardRewardSelectionScreen.RefreshOptions` 里一行 tween 定位），
/// **没有上限检查、不换行、不缩放**。vanilla 最多也就 4 张（基础 3 + 遗物「吃不完的糖」+1），
/// 所以够用；但盗贼这边「寻觅」能把奖励叠到 6 张以上，画布只有 2560 宽，再多就**往两侧溢出被裁**。
///
/// ## 做法（只改坐标与焦点，不碰容器结构）
///  1. **掐掉本体正在跑的排布 tween** —— 否则它会把我们摆好的位置覆盖回去；
///  2. 自己按网格算坐标（行内仍用 350px 间距，行间用实测卡高 + 行距）；
///  3. **重连焦点导航** —— 本体只连了左右（且首尾环绕），两行之后必须补上下，
///     否则手柄/键盘只能在同一行里打转。
///
/// ⚠️ 这是在**改本体的奖励界面**，补丁对所有卡牌奖励生效 —— 所以第一行就是"张数没超就立刻返回"。
/// ⚠️ 整段 try/catch：奖励界面绝不能因为这里出错而卡住（少个排版总比软锁强）。
/// ⚠️ 没做滚轮/滚动容器：实际张数（最多十张上下）两行就放得下，
///    真要做滚动得把卡片重新塞进 `ScrollContainer` 并接管裁剪，复杂度和出 bug 的面都大一个档。
/// </summary>
[HarmonyPatch(typeof(NCardRewardSelectionScreen), nameof(NCardRewardSelectionScreen.RefreshOptions))]
internal static class RewardRowWrapPatch
{
    /// <summary>单行最多几张；超过就分行。5 张是本体的原版上限（3+1 糖=4，留一张余量）。</summary>
    private const int MaxPerRow = 5;

    /// <summary>行内水平间距 —— 与本体 `_cardXOffset` 保持一致。</summary>
    private const float XSpacing = 350f;

    /// <summary>行间额外留白（在两行卡高之外再加这么多）。</summary>
    private const float RowGap = 20f;

    /// <summary>量不到卡高时的兜底行高。</summary>
    private const float FallbackRowHeight = 400f;

    [HarmonyPostfix]
    private static void Postfix(NCardRewardSelectionScreen __instance)
    {
        try
        {
            if (__instance._cardRow is not { } row) return;

            //⚠️ 只数**还活着**的：`QueueFreeSafely` 对池化节点（`NGridCardHolder : IPoolable`）是
            //   "立刻摘出父节点、延后归还池"，但非池化的子节点会留到帧末 —— 不排掉的话，
            //   连续两次 RefreshOptions 的瞬间可能把"待删的旧卡"算进来，进而误触换行、把真卡排歪。
            List<NGridCardHolder> holders =
                [.. row.GetChildren().OfType<NGridCardHolder>().Where(h => !h.IsQueuedForDeletion())];

            //★ 没超阈值就立刻收手：常规奖励（3~5 张）连一根手指都不碰。
            if (holders.Count <= MaxPerRow) return;

            //① 掐掉本体的排布 tween，免得它把我们的位置覆盖掉。
            __instance._cardTween?.Kill();

            //①′ 那条 tween 还负责"从黑淡入到白"（`TweenProperty(holder,"modulate",White,1.0).From(Black)`）——
            //   掐掉它就得我们自己把 modulate 摆正，否则卡片会停在暗色。
            //   池化节点（见上）尤其危险：它可能带着上一处界面的残留 modulate 回来。
            foreach (NGridCardHolder holder in holders)
            {
                holder.Modulate = Colors.White;
            }

            //② 网格：行数按每行 MaxPerRow 算，但每行张数**均分**（6 张 = 3+3，不是 5+1，看着才齐）。
            float rowHeight = holders[0].Size.Y * holders[0].Scale.Y;
            if (rowHeight <= 0f) rowHeight = FallbackRowHeight;
            rowHeight += RowGap;

            int rows = (holders.Count + MaxPerRow - 1) / MaxPerRow;
            int perRow = (holders.Count + rows - 1) / rows;

            for (int i = 0; i < holders.Count; i++)
            {
                int r = i / perRow;
                int c = i % perRow;
                int inThisRow = Math.Min(perRow, holders.Count - r * perRow);

                holders[i].Position = new Vector2(
                    (c - (inThisRow - 1) * 0.5f) * XSpacing,   // 行内居中
                    (r - (rows - 1) * 0.5f) * rowHeight);       // 整块竖直居中
            }

            //③ 焦点导航：行内左右环绕 + 跨行上下（本体只连了左右，两行后必须补上下）。
            for (int i = 0; i < holders.Count; i++)
            {
                int r = i / perRow;
                int c = i % perRow;
                int rowStart = r * perRow;
                int inThisRow = Math.Min(perRow, holders.Count - rowStart);

                Control holder = holders[i];
                holder.FocusNeighborLeft = holders[rowStart + (c > 0 ? c - 1 : inThisRow - 1)].GetPath();
                holder.FocusNeighborRight = holders[rowStart + (c < inThisRow - 1 ? c + 1 : 0)].GetPath();
                holder.FocusNeighborTop = NeighborInRow(holders, r - 1, c, perRow, rows);
                holder.FocusNeighborBottom = NeighborInRow(holders, r + 1, c, perRow, rows);
            }
        }
        catch (Exception e)
        {
            //排版出错也不能把奖励界面拖垮：退回本体排好的样子就好。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 奖励界面分行排版失败（保持本体单行排版）: {e.Message}");
        }
    }

    /// <summary>
    /// 取相邻行里同一列的那张（该行不够长就退到该行最后一张）；越界则指向自己（保持闭环、不停摆）。
    /// </summary>
    private static NodePath NeighborInRow(
        List<NGridCardHolder> holders, int row, int col, int perRow, int rows)
    {
        if (row < 0 || row >= rows)
        {
            return holders[Math.Clamp(col, 0, holders.Count - 1)].GetPath();
        }

        int rowStart = row * perRow;
        int inThatRow = Math.Min(perRow, holders.Count - rowStart);
        if (inThatRow <= 0) return holders[Math.Clamp(col, 0, holders.Count - 1)].GetPath();

        return holders[rowStart + Math.Min(col, inThatRow - 1)].GetPath();
    }
}
