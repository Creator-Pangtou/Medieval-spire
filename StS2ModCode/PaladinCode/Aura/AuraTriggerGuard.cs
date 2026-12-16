using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环触发的重入保护。
///
/// 「神授之术」把**会随机触发其他光环**的牌（神圣新星、审判光环）变成光环之后，
/// 光环链可能出现环：神圣新星在光环堆里随机挑到**自己**（堆里只有它时 100%），
/// 或者神圣新星 ↔ 审判光环互相挑中。触发链是异步递归（每一层都 await 下一层），
/// 环一旦成立就永远不返回——表现是战斗直接卡死、日志停在出牌那一刻、**没有任何异常**。
///
/// 口径：**同一张牌（同一实例）在一次触发链里只允许触发一次**。
/// 触发入口进集合、finally 出集合；随机挑选候选时也把"正在触发中的牌"排除掉
/// （否则会挑中一张必然被跳过的牌，白白消耗一次随机数）。
/// 用引用相等比较：同名牌的不同副本是不同实例，不该互相顶掉。
/// </summary>
internal static class AuraTriggerGuard
{
    private static readonly HashSet<CardModel> Active = new(ReferenceEqualityComparer.Instance);

    public static bool IsActive(CardModel card) => Active.Contains(card);

    /// <summary>进入触发；返回 false 表示这张牌已经在本次触发链里（递归），调用方直接跳过。</summary>
    public static bool TryEnter(CardModel card) => Active.Add(card);

    public static void Exit(CardModel card) => Active.Remove(card);
}
