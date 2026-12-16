using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 以毒攻毒（Poison Fight）——1 费能力，罕见卡（2026-12-02 作者重做：由「中毒+再生」改为反射能力）。
/// **每当你获得减益时，给予所有敌人同等减益**（可叠加：2 张 = 反射 2 倍；
/// 卡面 hover 的 power 说明会显示当前倍数）。
/// 反射逻辑在 <see cref="PoisonFightPower"/>。
/// </summary>
public sealed class PoisonFight : StS2Card
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonFightPower>()
    ];

    public PoisonFight()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<PoisonFightPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0（作者未指定升级内容；可叠加能力牌照常按降费升级）。
        EnergyCost.UpgradeBy(-1);
    }
}
