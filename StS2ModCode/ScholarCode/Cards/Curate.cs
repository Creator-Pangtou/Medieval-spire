using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 清理藏品（Curate）——普通技能：1 费，**消耗**。
/// **在本回合保留所有手牌。被保留的诅咒牌和状态牌获得虚无。**
/// 升级**去掉消耗**（设计稿 2026-11-29：「（消耗）」是升级效果的反向写法）。
///
/// · 整手保留照本体「均衡」「稳定血清」的口径：施加 <see cref="RetainHandPower"/>
///   （`Hook.ShouldFlush` 返回 false），**不要**逐张打单回合保留标记；
/// · 虚无给 `CardType.Curse / Status` 的手牌加 `CardKeyword.Ethereal`——
///   引擎在 `DoTurnEnd`（**先于** BeforeFlush/弃牌）就会把带虚无的手牌消耗掉，
///   所以哪怕整手被保留，这些诅咒/状态也会离手；
/// · 升级用 `RemoveKeyword(Exhaust)` 去掉本体关键词（Keywords = canonical + added − removed）。
/// </summary>
public sealed class Curate : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(CardKeyword.Retain),
            HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
        ]);

    public Curate()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        // 整手保留（照 Equilibrium）：一条 RetainHandPower 顶掉整个手牌的弃牌。
        await PowerCmd.Apply<RetainHandPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);

        foreach (CardModel card in PileType.Hand.GetPile(owner).Cards.ToList())
        {
            if (card.Type is not (CardType.Curse or CardType.Status)) continue;
            if (card.Keywords.Contains(CardKeyword.Ethereal)) continue;

            CardCmd.ApplyKeyword(card, CardKeyword.Ethereal);
        }
    }

    /// <summary>升级去掉「消耗」。</summary>
    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Exhaust);
}
