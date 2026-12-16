using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 潜行（Stealth）——1 费技能，普通卡。
/// 获得 8（11）点格挡；获得 2 层虚弱；下回合额外抽 2 张牌。
///
/// 升级**只加格挡**（8 → 11，+3），虚弱固定 2 层——原来升级会把虚弱 2→1，代价跟着变小，
/// 等于"升级同时变强两头"，2026-09-24 去掉了；2026-12-05 作者定稿为升级后 11 格挡。
/// </summary>
public sealed class Stealth : StS2Card
{
    /// <summary>
    /// 获得格挡的声明：本牌打出时确实调 <c>CreatureCmd.GainBlock</c>，所以必须为 true。
    /// 引擎按它自动补「格挡」hover（不声明就没有——这就是玩家报的"潜行的格挡没有 hover"），
    /// 并且「灵巧」附魔只认这个属性。其余 11 张加格挡的瘟疫卡都声明了，本牌是漏了。
    /// </summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new PowerVar<WeakPower>(2m),
        new PowerVar<DrawCardsNextTurnPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public Stealth()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<WeakPower>(choiceContext, Owner.Creature, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature, DynamicVars["DrawCardsNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 8→11（+3；虚弱固定 2 层，不再减少）。
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}