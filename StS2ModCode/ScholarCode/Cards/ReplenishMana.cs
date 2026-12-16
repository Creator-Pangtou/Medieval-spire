using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 补充魔力（Replenish Mana）——普通技能：1 费。
/// **获得 8（11）点格挡，失去 1（2）层枯竭。**
/// （2026-11-29 作者的重新设计：原来的「获得 1 点法力」随法力机制删除，改为失去枯竭。）
/// </summary>
public sealed class ReplenishMana : ScholarCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar("DepletionLoss", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]);

    public ReplenishMana()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        // 失去枯竭：没有枯竭时不生效，最多扣到 0（照「攻读」的做法）。
        decimal loss = DynamicVars["DepletionLoss"].BaseValue;
        if (loss <= 0m) return;
        if (owner.Creature.GetPower<DepletionPower>() is not { Amount: > 0 } depletion) return;

        loss = Math.Min(loss, depletion.Amount);
        if (loss <= 0m) return;

        await PowerCmd.Apply<DepletionPower>(
            choiceContext, owner.Creature, -loss, owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["DepletionLoss"].UpgradeValueBy(1m);
    }
}
