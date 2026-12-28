using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;   // Color（溅射特效的颜色）
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Potions;

/// <summary>
/// 技巧药水（Finesse Potion）—— 盗贼专属**普通**药水。获得 2 点「技巧」。
///
/// ## 逐条照本体力量药水（<c>StrengthPotion</c>）
/// 已反编译 `refs/default-v0.107.1` 与 `refs/beta-v0.111.0` **两个快照**，写法完全一致：
///  `PotionRarity.Common` + `PotionUsage.CombatOnly` + **`TargetType.AnyPlayer`** +
///  `PowerVar<T>(2m)` + 一条 power hover + `OnUse` 里
///  `AssertValidForTargetedPotion(target)` → `PlaySplashVfx(target, 色)` →
///  `PowerCmd.Apply<T>(choiceContext, target, 2, Owner.Creature, null)`。
///  ⚠️ 力量药水**在 0.107 就已经是 `AnyPlayer`**（"能对友军用的增益药水"一向如此；
///  记忆里那条"0.110 起 Self→AnyPlayer"说的是药水里**生成卡牌**的那 8 瓶）。所以这里
///  **不需要 `#if BETA`**，一份代码两树通用。
///
/// ## 单人直接喝 / 多人可丢给队友
/// `AnyPlayer` 的语义正是：单人局不做目标选择、直接用在自己身上；多人局弹目标选择，
/// 可选任意角色（含友军）。施加者记**喝药的人**（`Owner.Creature`）、承受者是选中目标 ——
/// 与力量药水一致，所以丢给队友时那一层技巧落在队友身上、来源算在自己头上。
///
/// ## 队友拿到技巧是什么效果
/// <see cref="FinessePower"/> 判的是"**非黑色牌**"（非盗贼卡池 = 不是 <c>ThiefCard</c>，含无色），
/// 对**别的角色**而言他们自己的牌全是非黑色 → 2 点技巧 ≈ **2 点力量 + 2 点敏捷**
/// （伤害与格挡各 +2，且是加算）。作者已知悉并按此设计。
///
/// ⚠️ 图标：本模组的药水图标由 <c>PotionImagePath</c> 找 `images/potions/finesse_potion.png`
/// （256×256），**目前没有图** → 自动回退本体占位图；出图后两棵树各放一份即可，不用改代码。
/// </summary>
[Pool(typeof(ThiefPotionPool))]
public sealed class FinessePotion : CustomPotionModel
{
    /// <summary>给的技巧点数（照力量药水写死 2）。</summary>
    private const decimal Charges = 2m;

    /// <summary>溅射特效的颜色（照力量药水那一手；取盗贼的金色调，作者想换改这一行即可）。</summary>
    private static readonly Color SplashTint = new("e8b84b");

    /// <summary>普通：进药水奖励池按普通档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Common;

    /// <summary>技巧是战斗内状态，所以只在战斗中用（力量药水同款）。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意角色（含友军）。理由见类注释。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：把图放到 images/potions/finesse_potion.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "finesse_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "finesse_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>描述里的 `{FinessePower}` 取自这里（改数值只动 <see cref="Charges"/>）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FinessePower>(Charges)
    ];

    /// <summary>技巧是可见 power，自带图标与说明。注意药水这边是 public override（见瓶中歌的注释）。</summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FinessePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        NCombatRoom.Instance?.PlaySplashVfx(target!, SplashTint);

        //施加者 = 喝药的人，承受者 = 选中的目标（单人恒为自己）。
        await PowerCmd.Apply<FinessePower>(choiceContext, target!,
            DynamicVars["FinessePower"].BaseValue, Owner.Creature, null);
    }
}
