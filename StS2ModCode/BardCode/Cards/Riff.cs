using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 重复曲（Rondeau）——2 费攻击（罕见）。**乐曲**。消耗。
/// 造成 4 点伤害。抽一张牌。在**弃牌堆**加入一张此牌的复制。
/// （升级后改为加入**抽牌堆**。）
///
/// 顺序是刻意的，**不能调换**：
///  1. 先造成伤害；
///  2. **再抽牌**——必须在塞复制之前。反过来的话，这次抽牌就可能把自己刚塞进去的复制抽上来；
///  3. 最后才塞复制。
/// 之后这张牌由引擎按"消耗"送进消耗堆（OnPlay 返回后立刻发生）。
///
/// 复制用 <c>CreateClone()</c>（本体「愤怒」就是这么往弃牌堆塞自己的复制的），
/// 所以**升级状态会被一起复制**，塞进去的是升级过的版本、不是白板。
///
/// **去处的意义**：普通版进弃牌堆 —— 它得等弃牌堆洗进抽牌堆、再被抽到才会响，
/// 是"慢一圈的循环"；升级版直接进抽牌堆 —— 抽到就**当场自动打出**（它是乐曲），
/// 于是能自接自续地滚起来（设计如此）。
///
/// 它**不拥有**"乐曲"以外的关键词；升级只改复制的去处，伤害、费用、抽取张数都不变。
/// </summary>
public sealed class Riff : BardCard
{
    /// <summary>抽取张数（固定 1，不随升级变化）。</summary>
    private const decimal DrawCount = 1m;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    public Riff()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        if (cardPlay.Target is { } target)
        {
            await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        //② 先抽牌（必须在塞复制之前，否则可能抽到自己刚塞的那张）。
        await CardPileCmd.Draw(choiceContext, DrawCount, owner);

        //③ 塞复制：普通版进**弃牌堆**（本体「愤怒」同款）；升级版进**抽牌堆**——
        //   抽牌堆里的复制下次被抽到时会**当场自动打出**（它是乐曲），所以这一步就是升级的收益。
        await AddCloneTo(owner, IsUpgraded ? PileType.Draw : PileType.Discard);
    }

    /// <summary>
    /// 造一张自己的复制（连同升级状态）塞进指定牌堆。
    /// <c>AddGeneratedCardToCombat</c> + <c>PreviewCardPileAdd</c> 是本体「愤怒」的写法。
    /// </summary>
    private async Task AddCloneTo(Player owner, PileType pile)
    {
        CardModel clone = CreateClone();

        CardCmd.PreviewCardPileAdd(
            await CardPileCmd.AddGeneratedCardToCombat(clone, pile, owner), 1.5f);
    }

    /// <summary>升级只改复制的去处（弃牌堆 → 抽牌堆），数值全都不变——所以这里什么都不做。</summary>
    protected override void OnUpgrade()
    {
    }
}
