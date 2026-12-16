using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 强韧（Toughen）——罕见技能：2 费，消耗。
/// 在 1 回合内获得 8（11）点韧性。
///
/// 走 <see cref="OneTurnTenacityPower"/>（撑过敌方回合、下回合开始扣回）。
/// 设计稿口径：**所有"1 回合内获得韧性"共用同一个 power**——神圣光环 / 坚定打击 / 强韧
/// 都挂在同一份借条上，层数直接相加，不再各挂各的来源牌。
/// </summary>
public sealed class Toughen : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<TenacityPower>(8m)
    ];

    public Toughen()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<OneTurnTenacityPower>(
            choiceContext, Owner.Creature, DynamicVars["TenacityPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["TenacityPower"].UpgradeValueBy(3m);
}
