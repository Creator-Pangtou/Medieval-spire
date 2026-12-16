using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Character;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 医疗箱（Medical Kit）——瘟疫医生的稀有遗物。
/// 使用药水时，获得 1 点最大生命值。
///
/// 用 AfterPotionUsed（药水效果结算完成后触发，同 PotentPotionPower 的还原时机）；
/// 加最大生命走 CreatureCmd.GainMaxHp（同 TissueCollectionPower）。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class MedicalKit : StS2Relic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    public override async Task AfterPotionUsed(PotionModel potion, Creature? target)
    {
        Flash();
        await CreatureCmd.GainMaxHp(Owner.Creature, 1m);
    }
}
