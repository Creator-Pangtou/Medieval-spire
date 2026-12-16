using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using StS2Mod.ScholarCode.Cards;

namespace StS2Mod.ScholarCode.Utils;

// 守藏选牌时，原版会借用手牌节点播放一个没有保存在 PlayPileTween 的缩放/位移动画。
// 仅在构建思考提示时让它走自带的独立卡面分支，保留原版暂停、恢复和联机提示。
[HarmonyPatch(typeof(NMultiplayerPlayerIntentHandler), "BeforeActionPausedForPlayerChoice")]
internal static class AllKnowingFormIntentPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var lookup = AccessTools.Method(typeof(NCard), nameof(NCard.FindOnTable),
            [typeof(CardModel), typeof(PileType?)]);
        var replacement = AccessTools.Method(typeof(AllKnowingFormIntentPatch), nameof(FindIntentCard));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(lookup)) instruction.operand = replacement;
            yield return instruction;
        }
    }

    private static NCard? FindIntentCard(CardModel card, PileType? overridePile)
    {
        var node = NCard.FindOnTable(card, overridePile);
        if (card is AllKnowingForm && card.Pile?.Type == PileType.Hand &&
            node?.GetParent() is NHandCardHolder holder && holder.CardNode == node)
            return null;

        return node;
    }
}
