using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 「呵护」追加守藏效果的**被动结算器**（隐藏 power，不进 buff 栏）。
///
/// 呵护可以给**任意手牌**（包括非学者牌）追加「守藏：耗能减少 e」；那些牌没有
/// `ScholarCard.BeforeFlush` 的代码路径，所以由这个隐藏 power 在回合末统一结算：
/// 手牌里带呵护标记、且本回合真的会被保留的牌，每层标记 -1 费。
/// 「会被保留」= 牌自己带保留/单回合保留，**或**整手不弃（`Hook.ShouldFlush` 为 false，
/// 例如本体稳定血清/均衡的 RetainHandPower、本模组酝酿）——判据收在 `HoardEffects`。
///
/// 主动触发（保养藏书/擦亮）不走这里，直接调 <see cref="HoardEffects.TriggerAsync"/>
/// 把学者守藏与呵护标记一起结算。
/// 只会在呵护真的选中过牌之后存在于玩家身上。
/// </summary>
public sealed class CareHoardPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => false;

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner.Player is not { } owner || player != owner) return;

        // 整手不弃（本体「稳定血清」/均衡的 RetainHandPower、本模组「酝酿」）也算"被保留"——
        // 这类效果不给每张牌打单回合保留标记，只看 ShouldRetainThisTurn 会漏。
        // 每次 flush 只查一次（Hook.ShouldFlush 要遍历一遍监听者）。
        bool handRetained = HoardEffects.HandWillBeRetained(player);

        foreach (CardModel card in PileType.Hand.GetPile(player).Cards.ToList())
        {
            if (!handRetained && !card.ShouldRetainThisTurn) continue;
            if (HoardEffects.CareMarkCount(card) <= 0) continue;

            // 守藏触发提示：被保留的牌闪一下白光（2026-11-29 作者要求）。
            HoardVisuals.FlashWhite(card);

            // 「象牙梳」计数：自带学者守藏的牌已在 ScholarCard.BeforeFlush 记过，这里跳过避免重复；
            // 只有呵护这一种守藏的牌（含非学者牌）在这里补记。
            if (card is not ScholarCard { HasHoardEffect: true })
            {
                await HoardEffects.NotifyHoardTriggered(choiceContext, player);
            }

            HoardEffects.TriggerCareMarks(card);
        }
    }
}
