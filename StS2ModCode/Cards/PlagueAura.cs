using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 疫病护体（Plague Aura）——2 费技能，罕见卡。
/// 获得 12（15）点格挡；本回合每次受到攻击，攻击者获得 4（5）层疫病。
/// </summary>
public sealed class PlagueAura : StS2Card
{
    private const string _auraKey = "Aura";

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new DynamicVar(_auraKey, 4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public PlagueAura()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        //挂上本回合的疫病反伤光环（回合结束消失）。
        await PowerCmd.Apply<PlagueAuraPower>(choiceContext, Owner.Creature, DynamicVars[_auraKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 12→15；反伤 4→5。
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars[_auraKey].UpgradeValueBy(1m);
    }
}