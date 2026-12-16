using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 闪转（Shift Flash）——2 费技能，罕见卡。
/// 获得 6（8）点格挡；给予目标与获得格挡量相同层数的灾厄和中毒。
/// </summary>
public sealed class ShiftFlash : StS2Card
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<DoomPower>()
    ];

    public ShiftFlash()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //获得实际格挡量（考虑力量/敏捷等修正），再按此数量施加。
        decimal block = await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<DoomPower>(choiceContext, target, block, Owner.Creature, this);
        await PowerCmd.Apply<PoisonPower>(choiceContext, target, block, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 6→8（灾厄/中毒按实际格挡量给，会跟着一起变）。
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}