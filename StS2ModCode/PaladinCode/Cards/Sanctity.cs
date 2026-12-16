using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 圣洁（Sanctity）——1 费稀有技能，消耗；升级获得保留。
/// 消耗手牌 / 抽牌堆 / 弃牌堆中所有带「不能被打出」关键词的牌，
/// 每消耗 1 张回复 1 点生命值。
/// </summary>
public sealed class Sanctity : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>
    /// 卡面文字里提到原版关键词「不能被打出」→ 手动挂它的原版 hover
    /// （这张牌本身不带 Unplayable 关键词，引擎不会自动加）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Unplayable)
    ];

    public Sanctity()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardModel> targets = [];

        foreach (PileType pileType in new[] { PileType.Hand, PileType.Draw, PileType.Discard })
        {
            targets.AddRange(pileType.GetPile(Owner).Cards
                .Where(card => card.Keywords.Contains(CardKeyword.Unplayable))
                .ToList());
        }

        int exhausted = 0;
        foreach (CardModel card in targets)
        {
            await CardCmd.Exhaust(choiceContext, card);
            exhausted++;
        }

        if (exhausted > 0)
        {
            await CreatureCmd.Heal(Owner.Creature, exhausted);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
