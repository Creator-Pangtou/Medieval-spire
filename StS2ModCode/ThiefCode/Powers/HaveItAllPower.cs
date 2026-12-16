using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Cards;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 应有尽有（Have It All）：**每当你打出一张非黑色的非工具牌，将一张普通工具放入手牌**。
///
/// ## 三个判据
///  1. **非黑色**：复用「技巧」的同一个谓词 <see cref="FinessePower.IsMyNonBlackCard"/>
///     （本模组"非黑色"的代码口径只写那一处，别在这里重写）；
///  2. **非工具**：打出的牌不带「工具」关键词 —— 这条不只是口径，也是**防自循环**：
///     生成的工具（无色 0 费）打出去时不会再次触发本效果；
///  3. **普通工具**：只发档次为 <see cref="CardRarity.Common"/> 的那三件（袖箭 / 烟雾弹 / 灌铅骰子），
///     与设计稿的"一张**普通**工具"一致 —— 稀有工具要靠 3 费的「一应俱全」或随机的「备用工具」。
///
/// 层数可叠：打出两张应有尽有 = 每触发一次发两张。
/// </summary>
public sealed class HaveItAllPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每次触发发几张（打出第二张就叠成两张）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay?.Card is not { } card) return;
        if (Owner.Player is not { } player) return;
        if (!FinessePower.IsMyNonBlackCard(card, Owner)) return;

        //防自循环：工具本身不触发（见类注释第 2 条）。
        if (card.Keywords.Contains(ThiefKeywords.Tool)) return;

        if (Owner.CombatState is not { } combatState) return;

        //一层一张（层数可叠）。
        for (int i = 0; i < Amount; i++)
        {
            await ThiefTool.CreateRandomToolInHand(player, combatState, CardRarity.Common);
        }
    }
}
