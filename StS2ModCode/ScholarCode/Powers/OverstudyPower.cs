using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 透支学习：**每个自己回合开始时，随机使 N 张手牌在本回合无法被打出**（N = 层数）。
///
/// · 锁牌 = 给手牌临时加 `CardKeyword.Unplayable`（引擎 `CanPlay` 会据此报
///   `HasUnplayableKeyword`）——不用 Bound 附魔（那是"一回合只能打一张被束缚牌"的语义，不是禁止打出）；
/// · 时机：`AfterPlayerTurnStart`（抽牌之后），只锁**当前还能打**的牌（已带 Unplayable 的跳过）；
/// · 解锁：自己回合结束（`BeforeSideTurnEnd`）把本回合锁过的牌的关键词移除；
///   另在 `AfterRemoved` 里兜底清一次（power 被外力移除时不能让牌永久锁死）。
/// </summary>
public sealed class OverstudyPower : ScholarPower
{
    private sealed class Data
    {
        public readonly List<CardModel> Locked = [];
    }

    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override object InitInternalData() => new Data();

    public override Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return Task.CompletedTask;
        if (Owner.IsDead) return Task.CompletedTask;

        Data data = GetInternalData<Data>();
        data.Locked.Clear();

        List<CardModel> candidates = PileType.Hand.GetPile(player).Cards
            .Where(c => !c.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();

        for (int i = 0; i < Amount && candidates.Count > 0; i++)
        {
            CardModel? card = player.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (card is null) break;

            candidates.Remove(card);
            data.Locked.Add(card);
            CardCmd.ApplyKeyword(card, CardKeyword.Unplayable);
        }

        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return Task.CompletedTask;

        UnlockAll();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        UnlockAll();
        return Task.CompletedTask;
    }

    private void UnlockAll()
    {
        Data data = GetInternalData<Data>();
        foreach (CardModel card in data.Locked)
        {
            CardCmd.RemoveKeyword(card, CardKeyword.Unplayable);
        }

        data.Locked.Clear();
    }
}
