using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 延音（Sustain）——1（0）费技能（罕见）。消耗。
/// **用琴音填满你的手牌**。
///
/// 实现照本体储君的「迫降」（Crash Landing）：按
/// <c>CardPile.MaxCardsInHand - 手牌张数</c> 算空位，逐张 <c>CreateCard&lt;LuteNote&gt;</c>，
/// 再 <c>CardPileCmd.AddGeneratedCardsToCombat</c> 一次性放进手牌。
/// 打出期间本牌已被 <c>AddDuringManualCardPlay</c> 移出手牌（它在 <c>OnPlay</c> 之前跑），
/// 所以空位算出来就是"填满"，不会少一张。
///
/// 与「律动」「滑弦」「古琴」同口径：发的一律是**普通琴音**。
/// 升级只改费用（1 → 0），发牌张数不变（永远是"补到满"）。
///
/// 描述里的「琴音」标金并挂**卡牌悬停**（<c>HoverTipFactory.FromCard&lt;LuteNote&gt;()</c>），
/// 与迫降对「碎屑」的处理相同——玩家要能直接看清琴音是什么牌。
/// </summary>
public sealed class Sustain : BardCard
{
    /// <summary>消耗（打完即离场）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到「琴音」——挂它的卡牌悬停（照迫降对碎屑的做法）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>()
    ];

    public Sustain()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        //手牌已满就什么都不做（迫降同款判据：MaxCardsInHand 是固定 10 的属性）。
        int slots = CardPile.MaxCardsInHand - PileType.Hand.GetPile(owner).Cards.Count;
        if (slots <= 0) return;

        List<CardModel> notes = [];
        for (int i = 0; i < slots; i++)
        {
            notes.Add(combatState.CreateCard<LuteNote>(owner));
        }

        await CardPileCmd.AddGeneratedCardsToCombat(notes, PileType.Hand, owner);
    }

    /// <summary>升级：费用 1 → 0（发牌张数不变，永远补满）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
