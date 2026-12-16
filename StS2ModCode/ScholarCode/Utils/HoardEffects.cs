using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Relics;

namespace StS2Mod.ScholarCode.Utils;

/// <summary>
/// 守藏效果的**统一触发口径**——同时覆盖三类守藏：
///   1. 学者牌自己的 <see cref="ScholarCard.OnHoardRetainedAsync"/>（含变形卷轴的标记）；
///   2. 「呵护」给**任意手牌**追加的「耗能减少 e」标记（<see cref="AddCareMark"/>）；
///   3. 主动触发（保养藏书 / 擦亮）与被动触发（回合末被保留）走同一套入口，
///      避免两条路各写一份、漏掉某类效果。
///
/// 被动触发时：学者牌自己的守藏在 <see cref="ScholarCard.BeforeFlush"/> 里结算，
/// 呵护标记由隐藏的 <see cref="Powers.CareHoardPower"/> 在 BeforeFlush 里结算；
/// 主动触发（保养藏书/擦亮）调 <see cref="TriggerAsync"/> 把两类一起结算。
///
/// 标记存在普通的 <c>SpireField</c> 上：战斗克隆重置、跨战斗归零，不需要存档字段。
/// 同一张牌可以被呵护叠多次，每次都是"追加一条效果"，层数 = 每次被保留时额外减的费。
/// </summary>
internal static class HoardEffects
{
    private static readonly SpireField<CardModel, int> CareMarks = new(_ => 0);

    /// <summary>这张牌身上的「呵护」追加效果层数。</summary>
    public static int CareMarkCount(CardModel card) => CareMarks[card];

    /// <summary>给这张牌追加一层「守藏：耗能减少 e」。</summary>
    public static void AddCareMark(CardModel card, int amount)
        => CareMarks[card] = CareMarks[card] + amount;

    /// <summary>这张牌当前是否拥有任意可触发的守藏效果。</summary>
    public static bool HasHoardEffect(CardModel card)
        => (card is ScholarCard scholar && scholar.HasHoardEffect) || CareMarks[card] > 0;

    /// <summary>
    /// 整个手牌这次回合末是否会被**整手保留**（不弃牌）——即引擎的 `Hook.ShouldFlush` 为 false。
    /// 本体「稳定血清」、均衡的 `RetainHandPower`，以及本模组的「酝酿」都是这条路：
    /// 它们**不会**给每张牌打单回合保留标记，所以不能只看 `ShouldRetainThisTurn`。
    /// </summary>
    public static bool HandWillBeRetained(Player player)
        => player.Creature.CombatState is not { } state || !Hook.ShouldFlush(state, player);

    /// <summary>
    /// 这张牌在这次回合末是否**会**被保留（守藏「被保留时」的口径，两条来源都要认）：
    ///   · 牌自己带保留 / 单回合保留（`ShouldRetainThisTurn`）；
    ///   · 整手不弃（<see cref="HandWillBeRetained"/>）。
    /// 2026-11-25 作者报「稳定血清的保留不触发守藏」——就是漏了第二条。
    /// </summary>
    public static bool WillBeRetainedThisFlush(CardModel card, Player player)
        => card.ShouldRetainThisTurn || HandWillBeRetained(player);

    /// <summary>主动触发一张牌的全部守藏效果（学者守藏 + 呵护追加）。</summary>
    public static async Task TriggerAsync(PlayerChoiceContext choiceContext, CardModel card)
    {
        // 主动触发也闪白光（擦亮 / 保养藏书等，2026-11-29 作者要求）。
        HoardVisuals.FlashWhite(card);

        // 一张牌一次主动触发记一次「守藏触发」（象牙梳），两类效果同时跑也只算一次。
        if (card.Owner is { } owner)
        {
            await NotifyHoardTriggered(choiceContext, owner);
        }

        if (card is ScholarCard scholar && scholar.HasHoardEffect)
        {
            await scholar.TriggerHoardEffectAsync(choiceContext);
        }

        TriggerCareMarks(card);
    }

    /// <summary>
    /// 通知该玩家身上的「象牙梳」：发生了一次守藏触发。
    /// 被动路径（回合末保留）里，同时带学者守藏与呵护标记的牌两个钩子都会跑，
    /// 由 <see cref="Powers.CareHoardPower"/> 跳过「是 ScholarCard 且自带守藏」的牌去重。
    /// </summary>
    public static async Task NotifyHoardTriggered(PlayerChoiceContext choiceContext, Player player)
    {
        foreach (RelicModel relic in player.Relics)
        {
            if (relic is IvoryComb comb)
            {
                await comb.OnHoardTriggered(choiceContext);
            }
        }
    }

    /// <summary>
    /// 只结算「呵护」追加的减费效果（在牌被保留时调用）。
    /// 每层让这张牌的耗能 -1，可叠加、最低 0（引擎自己钳）。
    /// </summary>
    public static void TriggerCareMarks(CardModel card)
    {
        int marks = CareMarks[card];
        if (marks <= 0) return;

        card.EnergyCost.AddThisCombat(-marks);
        card.InvokeEnergyCostChanged();
    }
}
