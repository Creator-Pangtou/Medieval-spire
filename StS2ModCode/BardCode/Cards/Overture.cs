using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 序幕曲（Overture）——1 费技能（稀有）。
/// **固有**（起手就在手牌）+ **乐曲**（抽到时自动打出）+ 消耗。抽 1（2）张牌。获得 1 点能量。
///
/// 净赚：自动打出时实付 0，却照样抽牌、回能量，然后进消耗堆——
/// 相当于"抽到时免费回能量并过牌"，只是不会留在牌库里。
///
/// 固有是**基础就有**的（设计稿那行没加括号，效果也从"升级获得"改成了常驻），
/// 所以它必定在起手抽牌时被抽到并自动打出，代价是吃掉一个开局手牌名额
/// （抽牌循环跑固定次数，自动打出不会补抽）——这条是设计上确认过的预期行为。
/// 升级改的是**抽牌张数**（1 → 2），能量固定 1 点不再随升级变化。
/// </summary>
public sealed class Overture : BardCard
{
    /// <summary>抽牌张数：基础 1，升级 +1（卡面用 {Cards:diff()} 显示）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1),
        new EnergyVar(1)
    ];

    /// <summary>固有 + 乐曲 + 消耗。内置关键词游戏会自动排布（固有最前、消耗最后）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Innate, BardKeywords.Melody, CardKeyword.Exhaust];

    public Overture()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    /// <summary>升级：抽牌 1 → 2（能量固定 1，不再随升级变化）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
