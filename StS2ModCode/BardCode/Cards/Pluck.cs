using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Random;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 拨弦（Pluck）——0 费技能（罕见）。抽 2（3）张牌，变化其费用。
///
/// 效果等同于游戏本体的「异蛇之眼」——注意遗物 SneckoEye 只是施加
/// <c>ConfusedPower</c>，真正的实现在那个 power 里，这里照它的做法：
///  - 用**专门的费用随机流** <c>RunState.Rng.CombatEnergyCosts</c>（不是选牌流）
///  - 范围 <c>NextInt(4)</c> = 0~3 均匀
///  - 用 SetThisCombat 设本场战斗的绝对费用
///  - 改完必须 <c>PlayRandomizeCostAnim()</c> 才会刷新卡面数字
///
/// 「本次抽到的牌」直接用 <c>CardPileCmd.Draw</c> 的返回值——它的契约就是
/// "从抽牌堆顶移进手牌的那几张"（XML 注释 &lt;returns&gt;Cards that were drawn.&lt;/returns&gt;，
/// 实现里每张牌都是 <c>result.Add(card)</c> 紧接 <c>Add(card, hand)</c>）。
///
/// ⚠️ 曾经用"抽牌前后的手牌差集"来求，那是**错的**，会把两种不该管的牌也算进来：
///  1. **连锁抽出来的牌**——某张乐曲牌被抽到后自动打出，它自己的效果又抽了牌，
///     这些牌也在手牌里"多出来"了，但它们不是拨弦抽的那几张；
///  2. **被效果拉回手牌的牌**——如落幕触发的休止符从弃牌堆回手。
/// 拨弦写的是"抽 2 张牌，变化其费用"，只该管自己抽的这几张。
/// </summary>
public sealed class Pluck : BardCard
{
    public Pluck()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //Draw 的返回值就是它从抽牌堆顶移进手牌的那几张牌，正是本牌要改费的对象。
        //先快照成 List 再遍历，不要抱着可枚举的实时视图改牌堆。
        List<CardModel> drawn = [.. await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner)];

        Rng rng = Owner.RunState.Rng.CombatEnergyCosts;

        foreach (CardModel card in drawn)
        {
            //已经不在手牌里的跳过。抽到的这几张里可能有乐曲牌——它在这一轮抽牌**内部**
            //就自动打出去、进了结算堆（见 BardCard.AfterCardDrawnEarly），
            //对它改费是白改，还会往它的修饰符链里留一条本场战斗都清不掉的垃圾。
            //CardPileCmd.Add 会先从旧牌堆移除再进新牌堆，所以一张牌只会属于一个牌堆。
            if (card.Pile?.Type != PileType.Hand) continue;

            //X 费牌与不可打出的牌不参与（对它们 SetThisCombat 不生效）。
            if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0) continue;

            //费用被锁定的牌（完美谢幕）也不参与：它靠 Late 钩子把费用钉死，
            //写进去的值读取时会被覆盖回去——玩家只会看到费用数字无意义地跳一下又落回原值，
            //白白浪费一次随机化名额，还往它的修饰符链里留一条永远清不掉的垃圾。
            //（card 的静态类型是 CardModel，所以要先模式匹配成 BardCard；
            //  游戏本体没有费用锁定的牌，只需要认本模组的标记。）
            if (card is BardCard bard && bard.HasFixedCost) continue;

            card.EnergyCost.SetThisCombat(rng.NextInt(4));
            NCard.FindOnTable(card)?.PlayRandomizeCostAnim();
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}
