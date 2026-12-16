using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 圣骑士的专属防御（Defend）——1 费 5 格挡，升级 +3（与其他角色的初始防御同数值）。
///
/// 对圣骑士而言这张牌比别的角色更重要：格挡挡住伤害会给「荣耀」，
/// 5 点格挡就是 5 点荣耀的潜在来源。
/// </summary>
public sealed class DefendPaladin : PaladinCard
{
    /// <summary>可以被"格挡加成"类效果识别（力量/敏捷同族判据靠它，别按 CardType 判）。</summary>
    public override bool GainsBlock => true;

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Defend];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    public DefendPaladin()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}
