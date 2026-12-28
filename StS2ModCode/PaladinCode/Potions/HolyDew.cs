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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Potions;

/// <summary>
/// 神圣滴露（Holy Dew）——圣骑士专属**稀有**药水。
/// 获得 3 层再生、3 层覆甲和 3 层临时韧性。
///
/// 临时韧性用统一的借条 <see cref="OneTurnTenacityPower"/>（真层数加到
/// <see cref="TenacityPower"/> 上，撑过敌方回合、下回合开始扣回）——与坚定打击 / 强韧 / 神圣光环
/// 共用同一份借条（2026-11-11 口径）。
///
/// 目标固定为自己（设计稿没写"可以丢给队友"）。
///
/// ⚠️ 图标：`images/potions/holy_dew.png`（256×256），**目前没有图** → 回退本体占位图。
/// </summary>
[Pool(typeof(PaladinPotionPool))]
public sealed class HolyDew : CustomPotionModel
{
    /// <summary>三种状态各给多少层。</summary>
    private const decimal Layers = 3m;

    /// <summary>溅射特效的颜色（神圣的金色）。</summary>
    private static readonly Color SplashTint = new("ffe9a8");

    /// <summary>稀有：进药水奖励池按稀有档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Rare;

    /// <summary>三种都是战斗内状态，所以只在战斗中用。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>对自己使用（设计稿未标注可丢给队友）。</summary>
    public override TargetType TargetType => TargetType.Self;

    /// <summary>图标：把图放到 images/potions/holy_dew.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "holy_dew.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "holy_dew_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>描述里的三个占位符都取自这里（改数值只动 <see cref="Layers"/>）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RegenPower>(Layers),
        new PowerVar<PlatingPower>(Layers),
        new PowerVar<OneTurnTenacityPower>(Layers)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>(),
        HoverTipFactory.FromPower<PlatingPower>(),
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        NCombatRoom.Instance?.PlaySplashVfx(target ?? Owner.Creature, SplashTint);

        // 读 DynamicVars 而不是常量 Layers：强效药翻倍的就是这三个变量。
        await PowerCmd.Apply<RegenPower>(
            choiceContext, Owner.Creature, DynamicVars["RegenPower"].BaseValue, Owner.Creature, null);
        await PowerCmd.Apply<PlatingPower>(
            choiceContext, Owner.Creature, DynamicVars["PlatingPower"].BaseValue, Owner.Creature, null);
        await PowerCmd.Apply<OneTurnTenacityPower>(
            choiceContext, Owner.Creature, DynamicVars["OneTurnTenacityPower"].BaseValue, Owner.Creature, null);
    }
}
