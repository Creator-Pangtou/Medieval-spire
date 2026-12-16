using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Character;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 羊皮纸（Parchment）——学者专属**普通**遗物：
/// **每场战斗开始时，额外抽 1 张已升级的牌。**
///
/// 形制照本体「预备行囊」BagOfPreparation：`ModifyHandDraw` 在第一回合把抽牌数 +1。
/// 区别在于这多抽的一张必须是**已升级**的牌——所以先在第一回合的开场抽牌之前，
/// 从抽牌堆里随机挑一张已升级的牌挪到**堆顶**（`MoveToTopInternal`，本体对「固有」
/// 牌就是这么排的，不发 UI 事件、无副作用），随后的开场抽牌自然把它抓进手牌；
/// 抽牌堆里没有已升级的牌时不加抽。
///
/// · 时机：`ModifyHandDraw` 只在 `CombatManager.SetupPlayerTurn` 里被调（回合开始、
///   开场抽牌之前），第一回合的 `TurnNumber == 1` 判定与本体遗物一致；
/// · 随机：`RunState.Rng.CombatCardSelection` —— 战斗内选牌的专用随机流，多人锁步同帧一致；
/// · 排除「本回合应沉底」的附魔牌（`ShouldStartAtBottomOfDrawPile`），
///   不拆这类牌的台。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class Parchment : ScholarRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (Owner is not { } owner || player != owner) return count;
        if (player.PlayerCombatState is not { TurnNumber: 1 }) return count;

        CardPile drawPile = PileType.Draw.GetPile(player);
        List<CardModel> candidates = drawPile.Cards
            .Where(c => c.IsUpgraded)
            .Where(c => c.Enchantment?.ShouldStartAtBottomOfDrawPile != true)
            .ToList();
        if (candidates.Count == 0) return count;

        CardModel? card = player.RunState.Rng.CombatCardSelection.NextItem(candidates);
        if (card is null) return count;

        Flash();
        drawPile.MoveToTopInternal(card);
        return count + 1m;
    }
}
