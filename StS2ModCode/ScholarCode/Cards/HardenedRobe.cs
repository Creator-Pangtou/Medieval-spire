using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 硬化法袍（Hardened Robe）——普通技能：1 费。
/// 获得 8（11）点格挡。**拥有枯竭时，这张牌的耗能为 0。**
///
/// 不是法术（不带法术词条），所以不受枯竭锁定；只是"有枯竭更便宜"。
/// 费用修正走 TryModifyEnergyCostInCombat，卡面数字实时跟着变。
/// 满足条件（有枯竭）时手牌描边发**金光**（本体 `ShouldGlowGoldInternal` 通道，
/// 与博学/华丽收场同一套；绿色"可打出"描边会被金色顶掉）。
/// </summary>
public sealed class HardenedRobe : ScholarCard
{
    /// <summary>拥有枯竭（费用被减为 0）时发金光。</summary>
    protected override bool ShouldGlowGoldInternal
        => !IsCanonical && Owner?.Creature?.GetPower<DepletionPower>() is { Amount: > 0 };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]);

    public HardenedRobe()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);
    }

    /// <summary>拥有枯竭时耗能为 0（卡面与实际扣费都走这条修正）。</summary>
    public override bool TryModifyEnergyCostInCombat(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this) return false;
        if (originalCost <= 0m) return false;
        if (Owner?.Creature?.GetPower<DepletionPower>() is not { Amount: > 0 }) return false;

        modifiedCost = 0m;
        return true;
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(3m);
}
