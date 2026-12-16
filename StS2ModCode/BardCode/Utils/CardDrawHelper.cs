using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.BardCode.Utils;

/// <summary>
/// 「抽取指定的牌」的公共实现——供「谱写乐章」「联动」这类
/// "从抽牌堆里挑出符合条件的牌拿进手牌"的效果使用。
///
/// **为什么必须走真正的 Draw，而不是 CardPileCmd.Add 置入手牌：**
/// 设计规则是"只要从抽牌堆**抽**出来就会触发乐曲，置入手牌则不会"。
/// 而 `Hook.AfterCardDrawn` / `History.CardDrawn` 全代码库**只有 CardPileCmd.Draw 一个调用点**，
/// 没有任何模型自己复刻这套流程。手工 Add + 手工发钩子会漏掉 ShouldDraw、手牌上限、
/// InvokeDrawn 等一串管线，所以这里改成"把目标挪到堆顶，再调一次真正的 Draw"。
///
/// **为什么一张一挪、一张一抽，而不是全挪到堆顶再 Draw(N)：**
/// 被抽出来的牌自己也可能抽牌（保养抽 2、间章抽 1、另一张谱写乐章…），
/// 那会把我们排在堆顶的牌先吃掉，于是 Draw(N) 改抽到普通牌。
/// 一张一挪就抢不走：每次 Draw 之前目标都在堆顶。
///
/// 传进来的序列必须先**快照**——抽出来的牌会当场自动打出（乐曲）、离开抽牌堆，
/// 抱着牌堆的实时视图遍历会出问题。
/// </summary>
public static class CardDrawHelper
{
    /// <summary>
    /// 把 <paramref name="cards"/> 里仍在抽牌堆的牌逐张抽进手牌。
    /// 中途已被别处抽走/移走的会跳过；抽牌被阻止或手牌满时，剩下的会留在抽牌堆。
    /// </summary>
    public static async Task DrawSpecific(PlayerChoiceContext choiceContext, Player player, IEnumerable<CardModel> cards)
    {
        CardPile drawPile = PileType.Draw.GetPile(player);

        foreach (CardModel card in cards)
        {
            if (card.Pile?.Type != PileType.Draw) continue;

            //CardPilePosition.Top 的语义就是索引 0，即"抽牌堆顶"。
            drawPile.MoveToTopInternal(card);
            await CardPileCmd.Draw(choiceContext, 1, player);
        }
    }
}
