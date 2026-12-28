using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

/// <summary>
/// 兽性：2 费能力（罕见，**同时是指令**）。获得 2(3) 点力量、2(3) 点敏捷。
///
/// 直接打出 → 加在**驯兽师**身上；
/// 交给野兽 → 执行时加在**那只野兽**身上（作者口径）。能力牌被野兽执行后
/// 如同一般打出能力：牌不进入任何牌堆、栏位回归空（执行器统一处理）。
/// </summary>
public sealed class BeastWithin : TrainerCommandCard
{
    /// <summary>卡面提到「力量/敏捷」（原版能力），要能 hover 查说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m),
        new PowerVar<DexterityPower>(2m),
    ];

    public BeastWithin() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override string FallbackPortraitPath => ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/devour_life.tres");

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GrantTo(choiceContext, Owner.Creature);
    }

    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext choiceContext, Creature beast, CardPlay execution)
    {
        if (!beast.IsAlive) return false;
        await GrantTo(choiceContext, beast);
        return true;
    }

    private async Task GrantTo(PlayerChoiceContext choiceContext, Creature target)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, target, DynamicVars.Strength.BaseValue, target, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, target, DynamicVars.Dexterity.BaseValue, target, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
        DynamicVars.Dexterity.UpgradeValueBy(1m);
    }
}
