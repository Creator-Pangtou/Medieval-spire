using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 出牌区（<see cref="NCombatUi.PlayContainer"/>）残留卡面的**兜底清理**。
///
/// 症状：一张牌打出并**击杀敌人**后，卡面一直停在屏幕中间的出牌区，直到战斗结束才随 UI 淡出
/// （2026-11-15 玩家日志：Coin Shot 杀死 Aeonglass Boss / 击杀时触发；不影响结算）。
///
/// 原因：卡牌打出时节点被放进 PlayContainer；结算完要把节点搬到结算堆（弃牌/消耗），
/// 但「击杀那一下」会让 <c>OnPlayWrapper</c> 里的 <c>CurrentCombatId == effectCombatId</c>
/// 结果搬运整段被跳过（或远端玩家的牌在本机的临时节点没有对应牌堆可搬），节点就留在了出牌区。
///
/// 这里只做**视觉兜底**：牌进 PlayContainer 后起一个本地计时器（与多人无关，纯 UI），
/// 每秒检查一次；当节点仍在出牌区、且已经不在 Play 牌堆（说明结算完了），就把节点隐藏。
/// * 只处理「结算堆 = 弃牌/消耗」以及「远端玩家的手牌」；本地玩家的手牌（保留）不碰，
///   避免把正常回到手牌的节点藏掉。
/// * 节点被复用/释放/已经离开出牌区时立即退出。
/// * 不 QueueFree：NCard 是池化活节点，隐藏即可，后续由引擎回收/重置（
///   <see cref="NCardPoolResetPatch"/> 会在复用时报 Visible 还原）。
/// </summary>
[HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.AddToPlayContainer))]
internal static class PlayContainerStaleCardPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatUi __instance, NCard card)
    {
        if (card?.Model is not { } model) return;
        TaskHelper.RunSafely(WatchAsync(__instance, card, model));
    }

    private static async Task WatchAsync(NCombatUi ui, NCard card, CardModel model)
    {
        for (int i = 0; i < 20; i++)
        {
            if (!GodotObject.IsInstanceValid(card) || !card.IsInsideTree()) return;
            if (!GodotObject.IsInstanceValid(ui)) return;
            if (card.GetParent() != ui.PlayContainer) return;
            if (card.Model != model) return;   // 节点被复用给别的牌了

            CardPile? pile = model.Pile;

            // 击杀最后一名敌人时，OnPlayWrapper 的结果搬运会被战斗结束跳过 → 牌的 Pile 仍是 Play；
            // 这种「战斗已经在收尾、牌还留在出牌区」的节点同样要藏掉（等 1 秒，避开正常结算动画）。
            bool combatEnding = CombatManager.Instance.IsOverOrEnding;

            if (combatEnding
                || pile is { Type: PileType.Discard or PileType.Exhaust }
                || (pile is { Type: PileType.Hand } && !LocalContext.IsMe(model.Owner)))
            {
                card.Visible = false;
                return;
            }

            await ui.ToSignal(
                ui.GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        }
    }
}
