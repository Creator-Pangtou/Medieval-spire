using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 增生（Proliferation）——1 费能力，稀有卡。
/// 自身有易伤时，攻击伤害提高 25%（升级 50%）；自身有虚弱时，获得格挡量提高同样幅度。
/// 升级：提升幅度 25%→50%（费用固定 1）。
/// </summary>
public sealed class Proliferation : StS2Card
{
    private const string _percentKey = "Percent";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_percentKey, 25m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        //2026-09-24 补：卡面提到格挡
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public Proliferation()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //直接传百分比（25/50）——power 的 Amount 是 int（不能存小数倍率），其钩子内换算 1+Amount/100。
        await PowerCmd.Apply<ProliferationPower>(choiceContext, Owner.Creature, DynamicVars[_percentKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：提升幅度 25%→50%（费用固定 1）。
        DynamicVars[_percentKey].UpgradeValueBy(25m);
    }
}
