using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 准备工作（Preparation）的延迟减费：被选中的牌**下回合**费用 -1。
///
/// 实现：按回合号标记（每张选中牌记录"打出准备工作的玩家回合号"），
/// 仅当"当前回合 == 标记回合 + 1"时 -1（TryModifyEnergyCostInCombat，
/// 影响卡面显示与打出扣费，CardEnergyCost.cs:118）。每张牌独立、天然过期
/// （下下回合自动恢复），多次打出互不污染（无全局 Active 状态）。
///
/// 标记用 SavedSpireField（**不是**普通字段/字典）：引擎 [SavedProperty] 白名单只收
/// int / int[] / 枚举 / ModelId / bool / string / 卡牌类，Dictionary 会被存档序列化直接抛异常；
/// 普通字段则压根不进存档 → 战斗中存档读档后标记丢失、减费静默失效。
/// SavedSpireField 走 BaseLib 的存档补丁，标记随卡牌一起存/取，两类问题都没有。
///
/// 时序（用户期望）：
///  - 本回合（准备工作打出）：选中牌费用正常（仅保留）。
///  - 下回合：费用 -1（AfterPlayerTurnStart 刷新卡面显示——TryModify 不触发显示刷新）。
///  - 打出：AfterCardPlayed 清标记——该牌费用恢复。
///  - 未打出：下下回合标记过期——自动恢复。
/// </summary>
public sealed class PreparationPower : StS2Power
{
    /// <summary>未标记哨兵值：回合号从 1 起，-1 不会等于任何"标记回合 + 1"。</summary>
    public const int NotMarked = -1;

    /// <summary>
    /// 卡 → 打出准备工作时的玩家回合号（TurnNumber）；仅下回合（回合号 + 1）生效。
    /// 存档名由 BaseLib 自动加类型前缀 → `CardModel_PreparationMarkedTurn`。
    /// </summary>
    public static readonly SavedSpireField<CardModel, int> MarkedTurn =
        new((CardModel _) => NotMarked, "PreparationMarkedTurn");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>
    /// 这个 power 只是"账本"：标记与减费都由钩子完成，玩家不需要看到状态栏图标。
    /// 隐藏不影响钩子派发（引擎注释：给"想在幕后做额外逻辑"的 power 用），只是不画图标、不产 hover。
    /// </summary>
    protected override bool IsVisibleInternal => false;

    /// <summary>费用修改：仅"标记回合的下一回合"生效 → 费用 -1（下限 0）。</summary>
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        int markedTurn = MarkedTurn[card];
        if (markedTurn != NotMarked && Owner.Player?.PlayerCombatState?.TurnNumber == markedTurn + 1)
        {
            modifiedCost = Math.Max(0m, originalCost - 1m);
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    /// <summary>
    /// 玩家回合开始：本回合生效的牌刷新卡面费用显示（TryModify 不触发显示刷新）。
    /// 过期无需清理：标记与"回合号 + 1"比较，天然失效（手里没打出的牌下下回合自动恢复）。
    /// </summary>
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner) return;
        int currentTurn = player.PlayerCombatState?.TurnNumber ?? 0;
        foreach (CardModel card in PileType.Hand.GetPile(player).Cards)
        {
            if (MarkedTurn[card] + 1 == currentTurn)
            {
                card.InvokeEnergyCostChanged(); // 生效：刷新卡面费用显示
            }
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// 打出后：该牌费用恢复（清掉标记）。
    /// ⚠️ 必须放在 <c>AfterCardPlayedLate</c>：普通 AfterCardPlayed 里「能力 → 遗物」的顺序会让
    /// 音乐盒（遗物）在 Power 之后克隆，若这里先把标记清了，复制品就继承不到准备工作的减费。
    /// Late 在所有普通 AfterCardPlayed 跑完之后才执行，复制品此时仍能读到原牌标记。
    /// </summary>
    public override async Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MarkedTurn[cardPlay.Card] = NotMarked;
        await Task.CompletedTask;
    }
}

/// <summary>
/// 复制品继承「准备工作」的下回合减费：音乐盒等用 <see cref="CardModel.CreateClone"/>
/// 复制打出的牌时，引擎不会复制 <see cref="PreparationPower.MarkedTurn"/> 这个 SpireField。
/// 原牌的标记在 <see cref="PreparationPower.AfterCardPlayedLate"/> 才清，所以克隆时仍读得到。
///
/// 语义（用户 2026-11-17 定）：复制品从**被复制的这一回合**重新计 —— 下回合费用 -1，
/// 打出（AfterCardPlayedLate 清标记）或该回合结束后自然过期；原牌的减费窗口已经过去的复制品不再获得。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.CreateClone))]
internal static class PreparationClonePatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, CardModel __result)
    {
        if (object.ReferenceEquals(__instance, __result)) return;
        if (__result.IsCanonical) return;

        int sourceMark = PreparationPower.MarkedTurn[__instance];
        if (sourceMark == PreparationPower.NotMarked) return;

        int currentTurn = __instance.Owner?.PlayerCombatState?.TurnNumber ?? 0;
        if (currentTurn <= 0) return;

        // 原牌的「下回合」已经过去（标记过期）→ 复制品不再获得。
        if (sourceMark + 1 < currentTurn) return;

        // 复制品按自己的「下回合」重新计：当前回合号 + 1 生效。
        PreparationPower.MarkedTurn[__result] = currentTurn;
    }
}
