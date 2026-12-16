using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 新章（New Chapter）——0 费技能（罕见）。
/// 抽 1 张牌。落幕：获得 1（2）点能量。
///
/// ⚠️ 0 费牌的落幕：判定是「实际费用 == 打出前的剩余能量」，费用为 0 时等价于
/// **剩余能量恰好为 0**。所以这张牌是「弹尽粮绝时补一手」——把能量花光后抽牌回能，
/// 而不是一张随时能白嫖能量的牌。这是设计上刻意的（已与作者确认）。
/// </summary>
public sealed class NewChapter : BardCard
{
    /// <summary>落幕。描述里手写金色关键词（游戏不会自动追加）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1),
        new EnergyVar(1)
    ];

    public NewChapter()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        //先抽牌再判定落幕——抽牌不改变能量，两者顺序不影响结果（合奏形态下触发多次）。
        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        });
    }

    /// <summary>滑弦强制触发：落幕 = 获得能量。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}
