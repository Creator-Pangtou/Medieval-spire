using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Potions;

/// <summary>
/// 纯净之水（Pure Water）——稀有品质瘟疫医生专属药水。
/// 清除自身所有减益（机制同模组净除卡 Purify）。
/// </summary>
[Pool(typeof(PlagueDoctorPotionPool))]
public sealed class PureWater : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    // AnyPlayer：单人使用即生效（自动对自己），不弹目标选择；对标原版 Swift Potion 等即时药水。
    public override TargetType TargetType => TargetType.AnyPlayer;

    // 图标：后续把图放到 StS2Mod/images/potions/pure_water.png 即自动生效（未放时回退原版占位图）。
    public override string? CustomPackedImagePath => "pure_water.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "pure_water_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        // 同净除（Purify）卡：清除所有减益（含临时型——如延缓的减力，它们也是负面效果）。
        // 单人时 target 即自身；多人对队友使用则清除队友的减益。
        List<PowerModel> debuffs = target!.Powers
            .Where(p => p.IsDebuff())
            .ToList();

        foreach (PowerModel debuff in debuffs)
        {
            await PowerCmd.Remove(debuff);
        }
    }
}
