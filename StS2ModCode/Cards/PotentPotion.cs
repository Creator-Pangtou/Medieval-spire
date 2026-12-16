using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 强效药（Potent Potion）——1（0）费能力，稀有卡。
/// 你的药水效果翻倍（参考杀戮尖塔 1 的神圣树皮：数值翻倍、生成类效果触发两次）。
/// </summary>
public sealed class PotentPotion : StS2Card
{
    public PotentPotion()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<PotentPotionPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0。
        EnergyCost.UpgradeBy(-1);
    }
}
