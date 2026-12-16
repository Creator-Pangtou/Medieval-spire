using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 圣光护体（Holy Light Ward）——罕见技能：2 费，消耗。
/// 将你当前的格挡、荣耀与韧性翻倍。升级后获得保留。
///
/// 格挡用 <see cref="ValueProp.Unpowered"/> 精确 +当前值（不走敏捷/荣耀等修正）；
/// 荣耀走 <see cref="GloryHelper.AddAsync"/>（负荣耀翻成更负，正荣耀受上限钳制）。
/// </summary>
public sealed class HolyLightWard : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GloryTip,
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public HolyLightWard()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 格挡翻倍算"从卡牌中获得格挡"：重铠加身（NoBlockPower）生效期间被完全挡住。
        // 精确翻倍仍用 Unpowered（不走敏捷/荣耀等修正），只额外尊重 NoBlockPower。
        int block = Owner.Creature.Block;
        if (block > 0 && Owner.Creature.GetPower<NoBlockPower>() == null)
        {
            await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Unpowered, null);
        }

        int glory = Owner.Creature.GetPower<GloryPower>()?.Amount ?? 0;
        if (glory != 0)
        {
            await GloryHelper.AddAsync(choiceContext, Owner.Creature, glory, Owner.Creature, this);
        }

        int tenacity = Owner.Creature.GetPower<TenacityPower>()?.Amount ?? 0;
        if (tenacity > 0)
        {
            await PowerCmd.Apply<TenacityPower>(
                choiceContext, Owner.Creature, tenacity, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
