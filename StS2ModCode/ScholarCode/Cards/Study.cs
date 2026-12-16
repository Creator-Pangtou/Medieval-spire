using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 攻读（Study）——普通技能：0 费。**抽 1 张牌，失去 1 层枯竭。**（升级获得**保留**）
///
/// 设计稿 2026-11-25 改：罕见技能（稀有度随文档从普通升为罕见）；基础版**不带保留**（括号里的保留是升级效果），
/// 枯竭固定只失去 1 层——升级不再加层数，改为 `AddKeyword(Retain)`。
/// 没有枯竭时"失去"不生效；有枯竭时最多扣到 0。
/// </summary>
public sealed class Study : ScholarCard
{
    /// <summary>每次失去的枯竭层数（固定 1，升级不再增加）。</summary>
    private const decimal DepletionLoss = 1m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]);

    public Study()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int draw = DynamicVars.Cards.IntValue;
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }

        if (owner.Creature.GetPower<DepletionPower>() is not { Amount: > 0 } depletion) return;

        decimal loss = Math.Min(DepletionLoss, depletion.Amount);
        if (loss <= 0m) return;

        await PowerCmd.Apply<DepletionPower>(choiceContext, owner.Creature, -loss, owner.Creature, this);
    }

    /// <summary>升级获得「保留」（设计稿：0费技能：（保留）抽1张牌……）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
