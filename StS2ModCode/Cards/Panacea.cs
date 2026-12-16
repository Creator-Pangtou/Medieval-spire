using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 万灵药（Panacea）——2（1）费能力，先古（Ancient）卡（2026-12-03 作者重做）。
/// **每回合开始时，失去所有减益效果。每失去一种减益效果，就随机获得 1 层增益效果。**
/// 升级：耗能 2 → 1（不再获得固有）。
///
/// 持续效果在 <see cref="PanaceaPower"/>（每回合开始清除减益并随机补增益）。
/// 随机增益池与奇异药水/剔除同源（<see cref="StS2Mod.StS2ModCode.Extensions.RandomPowerPools"/>），
/// 走 `Rng.CombatCardSelection` 共享流，多人一致。
///
/// Ancient 稀有度 + 职业池（继承 StS2Card 的 [Pool(PlagueDoctorCardPool)]）：
/// 与原版破击（Break）一致的双池显示（图鉴职业页 + "先古"筛选）；
/// Ancient 不进卡牌奖励，获取方式与幽魂形态/偏差认知类似——通过尘封魔典
/// （DustyTome）等先古遗物获得（选择池 = 角色卡池中 Ancient 稀有度的卡，自动包含）。
/// </summary>
public sealed class Panacea : StS2Card
{
    public Panacea()
        : base(2, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<PanaceaPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：耗能 2 → 1（2026-12-03 作者口径）。
        EnergyCost.UpgradeBy(-1);
    }
}
