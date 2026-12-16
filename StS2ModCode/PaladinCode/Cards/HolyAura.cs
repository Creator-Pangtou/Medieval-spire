using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神圣光环（Holy Aura）——1 费罕见技能，光环。
/// 光环效果：清除自身的易伤和脆弱；在 1 回合内获得 3（4）点韧性。
///
/// 临时韧性用 <see cref="OneTurnTenacityPower"/>（撑过敌方回合、下回合开始扣回）——
/// **所有"1 回合内获得韧性"共用同一个 power**（设计稿 2026-11-11 口径：
/// 神圣光环、坚定打击、强韧等叠加成同一份借条，不再各挂各的来源牌）。
/// </summary>
public sealed class HolyAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<TenacityPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<FrailPower>(),
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    public HolyAura()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        await PowerCmd.Remove<VulnerablePower>(Owner.Creature);
        await PowerCmd.Remove<FrailPower>(Owner.Creature);

        await PowerCmd.Apply<OneTurnTenacityPower>(
            choiceContext, Owner.Creature, DynamicVars["TenacityPower"].BaseValue, Owner.Creature, this);
    }

    /// <summary>「光环普照」：真实触发时队友也清除易伤/脆弱并获得同样的临时韧性。</summary>
    public override async Task TriggerAuraOnAllies(PlayerChoiceContext choiceContext)
    {
        foreach (Creature ally in AlliedPlayers)
        {
            await PowerCmd.Remove<VulnerablePower>(ally);
            await PowerCmd.Remove<FrailPower>(ally);
            await PowerCmd.Apply<OneTurnTenacityPower>(
                choiceContext, ally, DynamicVars["TenacityPower"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars["TenacityPower"].UpgradeValueBy(1m);
}
