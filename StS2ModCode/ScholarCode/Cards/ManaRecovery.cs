using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 法力回复（Mana Recovery）——罕见技能：0 费，**消耗**。
/// **失去 5 层枯竭；每失去 1 层枯竭，抽 1 张牌。**
/// （2026-11-29 作者改：原来是「失去所有枯竭、抽等量」，现在固定最多 5 层。）
/// **守藏**：失去 1 层枯竭。（不变）
/// **升级添加保留**（「（保留）」）。（不变）
/// </summary>
public sealed class ManaRecovery : ScholarCard
{
    /// <summary>本卡打出时最多失去的枯竭层数（固定 5，不随升级变化）。</summary>
    private const decimal DepletionLossCap = 5m;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Exhaust, ScholarKeywords.Hoard];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Depletion),
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)
        ]);

    public ManaRecovery()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int current = owner.Creature.GetPower<DepletionPower>()?.Amount ?? 0;
        int lost = (int)Math.Min(DepletionLossCap, current);
        if (lost <= 0) return;

        await PowerCmd.Apply<DepletionPower>(choiceContext, owner.Creature, -lost, owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, lost, owner);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);

    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;
        if (owner.Creature.GetPower<DepletionPower>() is not { Amount: > 0 }) return;

        await PowerCmd.Apply<DepletionPower>(choiceContext, owner.Creature, -1m, owner.Creature, this);
    }
}
