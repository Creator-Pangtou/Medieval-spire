using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 召还（Recall）的层数载体：每层在回合开始时把弃牌堆里的一张随机牌放入手牌。
///
/// 随机走 <c>RunState.Rng.CombatCardSelection</c>（与本体「痛殴」挑牌同一流，多人一致）。
/// 候选是弃牌堆**全部**牌（2026-11-16 设计稿改为「一张随机牌」，不再排除誓约/状态/诅咒等
/// 不可打出的牌，也不再做费用判断）。两端状态同步，多人下候选集一致。
/// 弃牌堆空时这一层空过；**手牌满时不空过**——照引擎自己的"加入手牌"惯例交给
/// <see cref="CardPileCmd.Add(CardModel, CardPile, CardPilePosition, AbstractModel?, bool)"/> 处理：
/// 它会在手牌已满（10 张）时自动改放弃牌堆并弹"手牌已满"提示。
/// </summary>
public sealed class RecallPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        CardPile discard = PileType.Discard.GetPile(player);
        CardPile hand = PileType.Hand.GetPile(player);

        for (int i = 0; i < Amount; i++)
        {
            if (discard.Cards.Count == 0) break;

            CardModel? card = player.RunState.Rng.CombatCardSelection.NextItem(discard.Cards);
            if (card is null) break;

            Flash();
            await CardPileCmd.Add(card, hand);
        }
    }
}
