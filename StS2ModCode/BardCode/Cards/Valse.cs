using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 圆舞曲（Valse）——3 费技能（罕见）。**乐曲** + 消耗。
/// 抽 2（3）张牌。
///
/// 一张大号过牌：抽到时自动打出，等于白赚 2（3）张手牌，代价是它占掉一个抽牌位、
/// 并且不会留在牌库里（消耗）。
///
/// 英文名用 <c>Valse</c>（圆舞曲的法文名）而不是 Waltz——Waltz 已经被「曼舞」占了。
///
/// 升级只加抽牌数（2 → 3），费用不变。
/// </summary>
public sealed class Valse : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public Valse()
        : base(3, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }

    /// <summary>升级：抽牌 2 → 3。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
