using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 法力护盾（Mana Shield）——罕见技能，**法术**：0 费。
/// 获得 4+智慧 点格挡。**守藏**：获得 2+智慧 点格挡。
/// **升级添加保留**（「（保留）」），基础版不带保留——要靠别的效果保留才会触发守藏。
///
/// 4（打出）与 2（守藏）都是蓝色（受智慧影响）且**不随升级变化**；升级只有一个词条。
/// 两条格挡都走会跑 `Hook.ModifyBlock` 预览的变量（`CalculatedBlockVar` / <see cref="BlockScaledVar"/>），
/// 卡面才会随敏捷变化（2026-11-26 修：之前用 `WisdomScaledVar`，卡面不吃敏捷）。
/// </summary>
public sealed class ManaShield : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        //打出：4 + 智慧（CalculatedBlockVar 预览时会跑 Hook.ModifyBlock，卡面吃敏捷）。
        new CalculationBaseVar(4m),
        new CalculationExtraVar(1m),
        new CalculatedBlockVar(ValueProp.Move).WithMultiplier(WisdomMultiplier),
        //守藏：2 + 智慧（基础值键不同，用 BlockScaledVar 同样跑格挡钩子）。
        new DynamicVar("HoardBase", 2m),
        new BlockScaledVar("CalculatedHoardBlock", "HoardBase", ValueProp.Move).WithMultiplier(WisdomMultiplier)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public ManaShield()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        decimal block = ((CalculatedVar)DynamicVars["CalculatedBlock"]).Calculate(null);
        if (block > 0m)
        {
            await CreatureCmd.GainBlock(owner.Creature, block, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);

    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;

        decimal block = ((CalculatedVar)DynamicVars["CalculatedHoardBlock"]).Calculate(null);
        if (block > 0m)
        {
            await GainBlockWithCardEnchantAsync(owner.Creature, block);
        }
    }

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
