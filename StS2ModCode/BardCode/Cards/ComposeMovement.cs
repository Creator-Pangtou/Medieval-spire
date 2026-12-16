using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 谱写乐章（Compose Movement）——1（0）费技能（罕见）。
/// 抽取抽牌堆中**不同能量消耗的牌各一张**。消耗。
///
/// 例：抽牌堆里有 0/1/1/2/3 费的牌 → 抽 4 张（0、1、2、3 费各一张）。
/// 同一费用有多张时**随机**取一张，随机流走 RunState.Rng.CombatCardSelection
/// （与项目里其它选牌一致，满足多人 lockstep 确定性）。
///
/// 「抽取」是真的走抽牌流程（见 <see cref="CardDrawHelper"/>），
/// 所以抽到的**乐曲牌会当场自动打出**——规则以"是否从抽牌堆抽出来"为准，
/// 置入手牌（如「即兴表演」的三选一）则不会触发。
/// </summary>
public sealed class ComposeMovement : BardCard
{
    /// <summary>消耗。描述里不手写——Exhaust 是原版关键词，说明由游戏自动追加。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public ComposeMovement()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //先按结算费用分组、把要抽的牌挑出来（快照）。
        //不能边遍历 drawPile.Cards 边动牌——抽出来会当场离开抽牌堆，遍历中途集合就变了。
        CardModel[] picked = PileType.Draw.GetPile(Owner).Cards
            .GroupBy(card => card.EnergyCost.GetResolved())
            .Select(group =>
            {
                CardModel[] bucket = [.. group];
                return bucket[Owner.RunState.Rng.CombatCardSelection.NextInt(bucket.Length)];
            })
            .ToArray();

        if (picked.Length == 0) return;

        //走真正的抽牌流程（不是 CardPileCmd.Add 置入手牌）——描述写的是"抽取"，
        //所以抽到的乐曲牌会当场自动打出。理由与实现细节见 CardDrawHelper。
        await CardDrawHelper.DrawSpecific(choiceContext, Owner, picked);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1 → 0。
        EnergyCost.UpgradeBy(-1);
    }
}
