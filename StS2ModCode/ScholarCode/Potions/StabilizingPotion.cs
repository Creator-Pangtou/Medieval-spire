using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Potions;

/// <summary>
/// 稳定药水（Stabilizing Potion）——学者专属**普通**药水：
/// **为 1 张手牌添加保留**（永久的 [gold]保留[/gold] 词条——照本模组「酝酿」的
/// `CardCmd.ApplyKeyword(card, CardKeyword.Retain)`，不是"本回合保留"）。
///
/// 目标口径 `TargetType.AnyPlayer`：单人=自己；多人=可选任意友军——
/// 选牌从**目标玩家**的手牌里选：`CardSelectCmd.FromHand` 在目标是远端玩家时
/// 会等那名玩家做选择（玩家选择同步器），选完照常同步。
/// 选择提示键：`STS2MOD-STABILIZING_POTION.selectionScreenPrompt`（potions 表）。
/// 图标：`images/potions/stabilizing_potion.png`，缺图回退本体占位图。
/// </summary>
[Pool(typeof(ScholarPotionPool))]
public sealed class StabilizingPotion : CustomPotionModel
{
    /// <summary>溅射特效颜色（稳定取的青绿色）。</summary>
    private static readonly Color SplashTint = new("8fd6c9");

    /// <summary>普通：进药水奖励池按普通档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Common;

    /// <summary>手牌保留只发生在战斗内。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己；多人=可选任意友军。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：`images/potions/stabilizing_potion.png`。</summary>
    public override string? CustomPackedImagePath => "stabilizing_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "stabilizing_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>药水不"拥有"关键词，悬停说明手动挂。</summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(CardKeyword.Retain)];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        Player receiver = target!.Player ?? Owner;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);

        // 从**目标玩家**的手牌里选 1 张；目标是远端玩家时由那名玩家来选（多人同步）。
        IEnumerable<CardModel> selected = await CardSelectCmd.FromHand(
            choiceContext, receiver,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            null, this);

        foreach (CardModel card in selected)
        {
            CardCmd.ApplyKeyword(card, CardKeyword.Retain);
        }
    }
}
