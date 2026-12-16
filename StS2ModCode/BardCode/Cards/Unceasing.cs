using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 不绝（Unceasing）——1（0）费能力（罕见）。
/// 2 回合内，你的活力和韵律不会被消耗。
///
/// 效果全在 <see cref="UnceasingPower"/> 里，这张卡只负责施加。
/// 层数就是**剩余回合数**（2），每次自己回合结束减 1，减到 0 自动消失。
///
/// 描述里提到活力/韵律，但不拥有它们（这张牌自己不产生也不触发），所以只挂 hover。
/// </summary>
public sealed class Unceasing : BardCard
{
    /// <summary>与 power 层数同名，描述里用 {UnceasingPower:diff()} 显示。</summary>
    private const string AmountKey = "UnceasingPower";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<UnceasingPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public Unceasing()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<UnceasingPower>(choiceContext, Owner.Creature,
            DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：费用 1 → 0（持续回合数不变）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
