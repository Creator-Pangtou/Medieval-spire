using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 快速演奏（Presto）——1 费攻击（普通）。
/// 造成 9（12）点伤害。升调：抽 1（2）张牌。降调：造成 9（12）点伤害。
///
/// 两个关键词**各自独立**：费用比上一张高就抽牌、比上一张低就再打一次，
/// 费用相等时两个都不成立（升调/降调数学上互斥，不可能同时）。
/// 两个效果都走 Trigger* 包装，所以合奏形态下会各自多结算一次。
///
/// 行文顺序照设计稿：先基础伤害、再升调（抽牌）、最后降调（再打一次）。
/// </summary>
public sealed class Presto : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new CardsVar(1)
    ];

    public Presto()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Strike(choiceContext, target, cardPlay);

        //升调：抽牌。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        });

        //降调：再打一次。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await Strike(choiceContext, target, cardPlay);
        });
    }

    /// <summary>滑弦强制触发：升调 = 抽牌；降调 = 再打一次。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword == BardKeywords.Upbeat)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            if (play?.Target is not { } target) return;
            await Strike(choiceContext, target, play);
        }
    }

    private async Task Strike(PlayerChoiceContext choiceContext, Creature target, CardPlay cardPlay)
    {
        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}
