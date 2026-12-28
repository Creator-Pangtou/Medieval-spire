using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Potions;

/// <summary>
/// 瓶装疫病（Bottled Plague）——普通品质瘟疫医生专属药水。
/// 对一名敌人使用：给予其 10 层疫病（回合结束时受伤害，层数减少时传播给所有敌人）。
/// </summary>
[Pool(typeof(PlagueDoctorPotionPool))]
public sealed class BottledPlague : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;

    // 图标：后续把图放到 StS2Mod/images/potions/bottled_plague.png 即自动生效（未放时回退原版占位图）。
    public override string? CustomPackedImagePath => "bottled_plague.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "bottled_plague_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlaguePower>(10m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        await PowerCmd.Apply<PlaguePower>(choiceContext, target!, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, null);
    }
}
