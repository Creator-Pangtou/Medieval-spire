using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 间奏曲（Interlude）——1 费技能（罕见）。
/// **乐曲**（抽到时自动打出）。**回声**（打出后回手）。抽 1（2）张牌。
///
/// 两者叠在一起的表现：被抽到时自动打出、抽 1 张牌、然后**回到手牌**——
/// 所以它既兑现了一次效果，又不会占掉一个手牌名额（对比「保养」那种不带回声的乐曲牌）。
///
/// 不会自循环：回手之后它不再处于"被抽到"的状态，乐曲只在抽到时触发。
/// 但它抽出来的牌若也是乐曲牌，会各自照常自动打出——牌库有限，自然终止。
/// </summary>
public sealed class Interlude : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, BardKeywords.Echo];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    public Interlude()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}
