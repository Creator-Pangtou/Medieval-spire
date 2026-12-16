using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 采集样本（Sample Collection）——1 费能力，罕见卡。
/// 每当你施加[减益]时，获得 1 点格挡。
/// **升级改为添加固有**（2026-12-02 作者口径，不再降费）。
/// </summary>
public sealed class SampleCollection : StS2Card
{
    private const string _blockKey = "Block";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_blockKey, 1m)
    ];

    /// <summary>卡面提到「格挡」的 hover 说明。
    /// 本牌是**能力牌**：格挡由它挂上的 power 触发，不是打出这张牌就获得，
    /// 所以 <c>GainsBlock</c> 理应为 false、不会自动补这条——只能像这样显式挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public SampleCollection()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<SampleCollectionPower>(choiceContext, Owner.Creature, DynamicVars[_blockKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：添加固有（2026-12-02 作者口径，不再降费）。
        AddKeyword(CardKeyword.Innate);
    }
}