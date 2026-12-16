using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ScholarCode.Utils;

/// <summary>重新计算手牌费用、动态预览和描述。单张卡的界面异常不影响其余手牌。</summary>
internal static class WisdomVisuals
{
    public static void RefreshHandSpells(Player player)
    {
        if (player.PlayerCombatState is null) return;
        foreach (CardModel card in PileType.Hand.GetPile(player).Cards)
        {
            try
            {
                if (SpellRules.IsSpell(card))
                    NCard.FindOnTable(card)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn($"[wisdom] {card.Id} 刷新失败 {e.Message}");
            }
        }
    }
}
