using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 答卷（Exam Sheet）——罕见技能：1 费，**每有一张已升级的手牌，获得 3（4）点格挡**。
///
/// 合计 = CalculationExtra(3/4) × 手牌中已升级的张数（这张牌已离手，不计自身）。
/// 卡面照本体「扯碎」TearAsunder：
///   · 基础文案只写每张的数值 `{CalculationExtra:diff()}`（3(4)，升级标绿）；
///   · 战斗中的实际总格挡用 `{InCombat:…|}` 条件括号追加（`（合计{CalculatedBlock:diff()}点）`）——
///     `CalculatedBlock`（CalculatedBlockVar，Props=Move）的预览值本身就跑了 `Hook.ModifyBlock`，
///     所以包含敏捷/脆弱/微型城堡等格挡修正，与真实 `GainBlock` 同口径；
///   · 卡牌奖励 / 百科 / 牌组预览不在战斗中，括号整段不显示，只看到原始版。
/// （2026-11-30 作者口径：括号要显示**合计**、且只在局内出现；参照「扯碎」。）
/// </summary>
public sealed class ExamSheet : ScholarCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new CalculationExtraVar(3m),
        new CalculatedBlockVar(ValueProp.Move)
            .WithMultiplier((card, _) => card.IsCanonical ? 0m : UpgradedHandCount(card))
    ];

    public ExamSheet()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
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
        => DynamicVars.CalculationExtra.UpgradeValueBy(1m);

    /// <summary>
    /// 手牌中**已升级**的张数——**不含自己**：打出时这张牌已离开手牌（进 Play 区），
    /// 预览也必须按"它离手后"算，否则升级过的答卷自己会被多算一张。
    /// </summary>
    private static decimal UpgradedHandCount(CardModel card)
        => !card.IsCanonical && card.Owner is { } owner
            ? PileType.Hand.GetPile(owner).Cards.Count(c => c.IsUpgraded && c != card)
            : 0;
}
