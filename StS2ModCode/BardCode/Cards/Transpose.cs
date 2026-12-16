using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 换位（Transpose）——0 费技能（罕见）。消耗。
/// 交换你的抽牌堆和弃牌堆，两者都**翻面**。抽 2（3）张牌。
///
/// 本体没有任何「交换牌堆」的现成实现（连一个 SwapPile 都没有），这里是用
/// <see cref="CardPileCmd.Add(IEnumerable{CardModel}, CardPile, CardPilePosition, AbstractModel?, bool)"/>
/// 的批量重载拼出来的：它内部对每张牌做 `RemoveFromCurrentPile` + `AddInternal`，
/// 并且维护 StateTracker 订阅与 UI 事件——**这正是不能图省事用
/// `CardPile.Clear()` / `CardPile.AddInternal()` 的原因**：
/// `CardModel.Pile` 是计算属性（在 owner 的牌堆里搜自己），所以底层操作表面上自洽，
/// 但会跳过 StateTracker 的订阅/退订，跟踪器与实际牌堆脱节 → 联机分叉、脏存档。
///
/// **顺序**（设计上拍板过）：两侧都**反转**，即"把弃牌堆倒扣到抽牌堆上"。
/// 于是弃牌堆里**最近**弃掉的那张成为新的牌堆顶（最先抽到）。
/// 反转两侧也让它成为**对合**——连打两张换位能精确回到原状。
/// 本体对弃牌堆的顺序没有任何约定（抽牌堆空了一律洗牌，也没有任何效果读弃牌堆的某一端），
/// 所以顺序是纯设计选择，不存在"更符合引擎惯例"的答案。
///
/// ⚠️ 交换必须写在 OnPlay 里：此时这张牌位于 Play 堆，不会被自己卷进去。
/// 若挪到 AfterCardPlayed，它已经进了消耗堆，交换会把它自己也搬走。
///
/// ⚠️ 快照必须在任何移动之前取全——`CardPile.Cards` 是只读视图，底层 List 会被 Add 改掉，
/// 边遍历边改会炸。
///
/// 无随机 → 多人确定性没问题。刻意不用 `CardPilePosition.Random`，那会拉
/// `RunState.Rng.Shuffle` 的计数器，白白与其它效果共用随机流。
///
/// 一次搬三十来张也不会有视觉问题：抽牌堆/弃牌堆里的牌本来就没有 NCard 节点，
/// 批量 Add 会走"改了归属但没有节点"的分支，不会逐张飞牌。
/// </summary>
public sealed class Transpose : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public Transpose()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        CardPile drawPile = PileType.Draw.GetPile(owner);
        CardPile discardPile = PileType.Discard.GetPile(owner);

        //两个快照必须在任何移动之前取全（见类注释）。
        //抽牌堆的索引 0 是牌堆顶（下一个被抽到的），弃牌堆的索引 0 是最早弃掉的。
        List<CardModel> drawCards = [.. drawPile.Cards];
        List<CardModel> discardCards = [.. discardPile.Cards];

        //"倒扣"：两侧都反转。
        drawCards.Reverse();
        discardCards.Reverse();

        //先搬弃牌堆进抽牌堆，再把原来的抽牌堆搬进弃牌堆。
        //第二步会把第一步之后仍留在抽牌堆里的旧牌逐张摘走（Add 内部先 RemoveFromCurrentPile），
        //所以走完两步，两堆内容恰好对调。
        await CardPileCmd.Add(discardCards, drawPile, CardPilePosition.Bottom);
        await CardPileCmd.Add(drawCards, discardPile, CardPilePosition.Bottom);

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, owner);
    }

    /// <summary>升级：抽牌 2 → 3。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
