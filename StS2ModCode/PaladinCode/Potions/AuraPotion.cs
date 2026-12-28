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
using MegaCrit.Sts2.Core.Random;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Potions;

/// <summary>
/// 光环药水（Aura Potion）——圣骑士专属**罕见**药水。获得并打出一张随机光环牌。
///
/// 随机池与援军 / 增援光环 / 金色徽章同一口径：<see cref="PaladinAuraCard.RandomGenerationCandidates"/>
/// （排除初阶光环、Ancient / Event / Token）；随机走 `Rng.CombatCardGeneration`，多人一致。
///
/// **可丢给队友**（`TargetType.AnyPlayer`）：牌按**目标玩家**创建（`CreateCard(canonical, 目标)`）
/// 并自动打出——光环会进那名玩家的光环堆、`AuraManagerPower` 也挂在他身上。
/// 单人局不弹选择、恒为自己。
///
/// ⚠️ 图标：`images/potions/aura_potion.png`（256×256），**目前没有图** → 回退本体占位图。
/// </summary>
[Pool(typeof(PaladinPotionPool))]
public sealed class AuraPotion : CustomPotionModel
{
    /// <summary>溅射特效的颜色（光环的金色）。</summary>
    private static readonly Color SplashTint = new("ffd75e");

    /// <summary>罕见：进药水奖励池按罕见档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Uncommon;

    /// <summary>光环牌要在战斗里才打得出去。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意角色（含友军）。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：把图放到 images/potions/aura_potion.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "aura_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "aura_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    /// <summary>描述里的 {Cards} 取自这里：打出几次（强效药翻倍 → 同一张牌打两次）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        // 拿到的牌归**目标玩家**（丢给队友时就是队友的光环）。
        if (target?.Player is not { } recipient) return;
        if (recipient.Creature.CombatState is not { } combatState) return;

        List<CardModel> pool = PaladinAuraCard.RandomGenerationCandidates(
            recipient, excludeBasic: true);
        if (pool.Count == 0) return;

        // 翻倍 = 打两张：**每张独立抽一次随机**（作者口径 2026-11-12）。
        // 多消耗一格 Rng.CombatCardGeneration 不影响 lockstep——所有端跑同一份代码、
        // 按相同顺序消费随机流，抽到的两张牌两端必然一致。
        Rng rng = recipient.RunState.Rng.CombatCardGeneration;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);

        int plays = DynamicVars.Cards.IntValue;
        if (plays < 1) plays = 1;
        for (int i = 0; i < plays; i++)
        {
            CardModel canonical = pool[rng.NextInt(pool.Count)];
            CardModel generated = combatState.CreateCard(canonical, recipient);
            await CardCmd.AutoPlay(choiceContext, generated, null);
        }
    }
}
