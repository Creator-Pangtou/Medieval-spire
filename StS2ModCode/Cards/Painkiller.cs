using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 止痛药（Painkiller）——1 费能力，罕见卡。
/// **失去 3 点生命值**（2026-12-02 作者：由「失去 1 点最大生命值」改为失去 3 点生命值）。
/// 每回合结束时获得 5（7）点格挡。
/// </summary>
public sealed class Painkiller : StS2Card
{
    private const string _blockKey = "Block";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_blockKey, 5m)
    ];

    /// <summary>卡面提到「格挡」的 hover 说明。
    /// 本牌是**能力牌**：格挡由它挂上的 power 触发，不是打出这张牌就获得，
    /// 所以 <c>GainsBlock</c> 理应为 false、不会自动补这条——只能像这样显式挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public Painkiller()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //失去 3 点生命值（2026-12-02 作者口径：不再是最大生命值；代价即时生效、不可格挡不计力量）。
        await CreatureCmd.Damage(choiceContext, Owner.Creature, 3m,
            ValueProp.Unblockable | ValueProp.Unpowered, this, null);
        await PowerCmd.Apply<PainkillerPower>(choiceContext, Owner.Creature, DynamicVars[_blockKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 6→8（不再给固有）。
        DynamicVars[_blockKey].UpgradeValueBy(2m);
    }
}
