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
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Potions;

/// <summary>
/// 韧性药水（Tenacity Potion）——圣骑士专属**普通**药水。获得 1 点韧性。
///
/// 逐条照本体力量药水 / 盗贼的技巧药水：`PotionRarity.Common` + `PotionUsage.CombatOnly` +
/// **`TargetType.AnyPlayer`** + `PowerVar<TenacityPower>(1)` + 一条 power hover +
/// `OnUse` 里 `AssertValidForTargetedPotion(target)` → 溅射特效 →
/// `PowerCmd.Apply<TenacityPower>(choiceContext, target, 1, Owner.Creature, null)`。
///
/// `AnyPlayer` 的语义：单人局不弹选择、直接用在自己身上；多人局弹目标选择，可丢给队友
/// （层数落在队友身上，施加者记喝药的人）。力量药水在 0.107 就已经是 AnyPlayer，所以不需要版本分叉。
///
/// ⚠️ 图标：`images/potions/tenacity_potion.png`（256×256），**目前没有图** → 回退本体占位图。
/// </summary>
[Pool(typeof(PaladinPotionPool))]
public sealed class TenacityPotion : CustomPotionModel
{
    /// <summary>给的韧性点数。</summary>
    private const decimal Charges = 1m;

    /// <summary>溅射特效的颜色（取圣骑士的淡金色，想换改这一行）。</summary>
    private static readonly Color SplashTint = new("e6d59a");

    /// <summary>普通：进药水奖励池按普通档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Common;

    /// <summary>韧性是战斗内状态，所以只在战斗中用（力量药水同款）。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意角色（含友军）。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：把图放到 images/potions/tenacity_potion.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "tenacity_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "tenacity_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>描述里的 `{TenacityPower}` 取自这里（改数值只动 <see cref="Charges"/>）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<TenacityPower>(Charges)
    ];

    /// <summary>韧性是可见 power，自带图标与说明（药水这边是 public override）。</summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<TenacityPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        NCombatRoom.Instance?.PlaySplashVfx(target!, SplashTint);

        // 施加者 = 喝药的人，承受者 = 选中的目标（单人恒为自己）。
        // 读 DynamicVars 而不是常量 Charges：强效药翻倍的就是这个变量。
        await PowerCmd.Apply<TenacityPower>(
            choiceContext, target!, DynamicVars["TenacityPower"].BaseValue, Owner.Creature, null);
    }
}
