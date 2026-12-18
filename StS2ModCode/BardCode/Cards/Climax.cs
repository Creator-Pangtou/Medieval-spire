using MedievalSpire.CardEffects;
using StS2Mod.BardCode.Utils;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 高潮（Climax）——2 费技能（稀有）。消耗（升级后获得保留）。
/// **升调**：按耗能从低到高，打出抽牌堆中每种耗能的牌各一张。
///
/// 「每种耗能各一张」的挑牌口径**照抄「谱写乐章」**：按**真实费用**
/// （<c>EnergyCost.GetResolved()</c>）分组，每组用 <c>Rng.CombatCardSelection</c> 随机挑一张
/// （专门的随机流，多人同步）。区别只在最后一步——谱写乐章是**抽**上来，这里直接**打出**。
///
/// 打出的顺序**必须从低到高**，这不是装饰：那些牌自己会参与升调/降调链
/// （本牌基础费用为 2，首张牌耗能更低时构成降调、后面的逐级升高构成升调），
/// 顺序一乱联动就全变了。所以挑完先 <c>OrderBy</c> 再逐张打。
///
/// 打出走 <c>CardCmd.AutoPlay</c>——**免费**（与「乐曲」同一套：引擎内部把实付写死为 0），
/// 设计上确认过。需要选目标的牌由引擎从 <c>Rng.CombatTargets</c> 随机挑一个，同样多人同步。
///
/// 逐张打之前要复查 `card.Pile?.Type == PileType.Draw`：前一张自动打出可能连带
/// 洗牌、抽牌或把牌挪走（乐曲自动打出、遗物触发等），快照里的牌未必还在抽牌堆里。
///
/// 效果整段挂在升调里，所以「合奏形态」会让它多跑几遍（每遍都重新挑牌）。
/// </summary>
public sealed class Climax : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, CardKeyword.Exhaust];

    public Climax()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is null) return;

        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            //① 先按真实费用分组、每组随机挑一张（快照）。
            //不能边遍历边动牌——打出去会当场离开抽牌堆，遍历中途集合就变了。
            CardModel[] picked = PileType.Draw.GetPile(owner).Cards
                .GroupBy(card => card.EnergyCost.GetResolved())
                .Select(group =>
                {
                    CardModel[] bucket = [.. group];
                    return bucket[owner.RunState.Rng.CombatCardSelection.NextInt(bucket.Length)];
                })
                .OrderBy(card => card.EnergyCost.GetResolved())
                .ToArray();

            if (picked.Length == 0) return;

            //② 从低到高逐张打出（免费）。
            var rise = new CombatFlourish.AscendingScore(owner.Creature);
            foreach (CardModel card in picked)
            {
                if (card.Pile?.Type != PileType.Draw) continue;
                card.Played += rise.Step;
                try { await AutoPlayEnergySnapshot.PlaySingle(choiceContext, card); }
                finally { card.Played -= rise.Step; }
            }
            rise.Finish();
        });
    }

    /// <summary>滑弦强制触发：升调 = 按费用从低到高打出抽牌堆中每种费用各一张。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Upbeat) return;
        if (Owner is not { } owner) return;

        CardModel[] picked = PileType.Draw.GetPile(owner).Cards
            .GroupBy(card => card.EnergyCost.GetResolved())
            .Select(group =>
            {
                CardModel[] bucket = [.. group];
                return bucket[owner.RunState.Rng.CombatCardSelection.NextInt(bucket.Length)];
            })
            .OrderBy(card => card.EnergyCost.GetResolved())
            .ToArray();

        if (picked.Length == 0) return;

        var rise = new CombatFlourish.AscendingScore(owner.Creature);
        foreach (CardModel card in picked)
        {
            if (card.Pile?.Type != PileType.Draw) continue;
            card.Played += rise.Step;
            try { await AutoPlayEnergySnapshot.PlaySingle(choiceContext, card); }
            finally { card.Played -= rise.Step; }
        }
        rise.Finish();
    }

    /// <summary>升级：获得保留（设计稿里的 `（保留）`——括号内是"升级后才获得"）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
