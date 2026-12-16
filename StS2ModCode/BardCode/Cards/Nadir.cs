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
/// 低谷（Nadir）——1 费技能（稀有）。
/// **降调**：按**从高到低**的顺序，打出抽牌堆中每种耗能的牌各一张。消耗。
///
/// 与「高潮」（Climax）严格互为镜像：那边是升调 + 从低到高，这边是降调 + 从高到低。
/// 低费先手方便垫场，高费先手则是**先花大钱、再用小的收尾**——
/// 配合落幕（能量正好花光）时，从高到低更容易在最后一张上踩准那个数。
///
/// 实现与高潮完全一致，只有两处不同：触发的是降调、排序方向取反。
/// 挑牌、去重、跳过被挪走的牌这些细节的原因见 Climax 的类注释。
///
/// 升级获得**保留**（设计稿里的 `（保留）`）。
/// </summary>
public sealed class Nadir : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Downbeat, CardKeyword.Exhaust];

    public Nadir()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is null) return;

        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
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
                .OrderByDescending(card => card.EnergyCost.GetResolved())   //低→高 的反面
                .ToArray();

            if (picked.Length == 0) return;

            //② 从高到低逐张打出（免费）。
            foreach (CardModel card in picked)
            {
                if (card.Pile?.Type != PileType.Draw) continue;   //中途被挪走就跳过

                await AutoPlayEnergySnapshot.PlaySingle(choiceContext, card);
            }
        });
    }

    /// <summary>滑弦强制触发：降调 = 按费用从高到低打出抽牌堆中每种费用各一张。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Downbeat) return;
        if (Owner is not { } owner) return;

        CardModel[] picked = PileType.Draw.GetPile(owner).Cards
            .GroupBy(card => card.EnergyCost.GetResolved())
            .Select(group =>
            {
                CardModel[] bucket = [.. group];
                return bucket[owner.RunState.Rng.CombatCardSelection.NextInt(bucket.Length)];
            })
            .OrderByDescending(card => card.EnergyCost.GetResolved())
            .ToArray();

        if (picked.Length == 0) return;

        foreach (CardModel card in picked)
        {
            if (card.Pile?.Type != PileType.Draw) continue;
            await AutoPlayEnergySnapshot.PlaySingle(choiceContext, card);
        }
    }

    /// <summary>升级：获得保留（设计稿里的 `（保留）`——括号内是"升级后才获得"）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
