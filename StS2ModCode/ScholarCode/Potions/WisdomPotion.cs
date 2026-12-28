using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Potions;

/// <summary>
/// 智慧药水（Wisdom Potion）——学者专属**罕见**药水：**获得 1 点智慧。**
///
/// 逐条照本体「力量药水」：`PotionRarity.Uncommon` + `PotionUsage.CombatOnly` +
/// **`TargetType.AnyPlayer`**（单人=自己、不弹目标选择；多人=可选任意友军，
/// 层数落在选中的目标身上，施加者记喝药的人）+ `PowerVar&lt;WisdomPower&gt;` +
/// 一条 power hover + `AssertValidForTargetedPotion` → 溅射特效 → `PowerCmd.Apply`。
///
/// 数值走 `DynamicVars["Wisdom"]` 而不是常量：**强效药翻倍**翻的就是这个变量。
/// 图标：把图放到 `images/potions/wisdom_potion.png`（256×256）即自动生效，缺图回退本体占位图。
/// </summary>
[Pool(typeof(ScholarPotionPool))]
public sealed class WisdomPotion : CustomPotionModel
{
    /// <summary>溅射特效颜色（智慧取的紫罗兰调，想换改这一行）。</summary>
    private static readonly Color SplashTint = new("b39ddb");

    /// <summary>罕见：进药水奖励池按罕见档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Uncommon;

    /// <summary>智慧是战斗内状态，只在战斗中用（力量药水同款）。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意友军。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：`images/potions/wisdom_potion.png`。</summary>
    public override string? CustomPackedImagePath => "wisdom_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "wisdom_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WisdomPower>("Wisdom", 1m)];

    /// <summary>药水不"拥有"关键词/power，悬停说明要手动挂。</summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<WisdomPower>()];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        NCombatRoom.Instance?.PlaySplashVfx(target!, SplashTint);

        // 施加者 = 喝药的人，承受者 = 选中的目标（单人恒为自己）。
        await PowerCmd.Apply<WisdomPower>(
            choiceContext, target!, DynamicVars["Wisdom"].BaseValue, Owner.Creature, null);
    }
}
