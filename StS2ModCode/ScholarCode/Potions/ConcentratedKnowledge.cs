using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Potions;

/// <summary>
/// 浓缩学识（Concentrated Knowledge）——学者专属**稀有**药水：
/// **升级你的全部卡牌**（等价于打出本体「神化」Apotheosis）。
///
/// 升级口径逐字照 Apotheosis：遍历 `PlayerCombatState.AllCards`（手牌/抽牌堆/弃牌堆/消耗堆/出牌区），
/// 对 `IsUpgradable` 的牌逐个 `CardCmd.Upgrade`。
///
/// 目标口径同力量药水 `TargetType.AnyPlayer`：单人=自己；多人=可选任意友军，
/// **升级的是被选中玩家的全部战斗牌**（不是喝药者的）。
/// 图标：`images/potions/concentrated_knowledge.png`，缺图回退本体占位图。
/// </summary>
[Pool(typeof(ScholarPotionPool))]
public sealed class ConcentratedKnowledge : CustomPotionModel
{
    /// <summary>溅射特效颜色（学识的金色）。</summary>
    private static readonly Color SplashTint = new("e6c15c");

    /// <summary>稀有：进药水奖励池按稀有档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Rare;

    /// <summary>升级的是战斗克隆，只在战斗中用。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己；多人=可选任意友军。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：`images/potions/concentrated_knowledge.png`。</summary>
    public override string? CustomPackedImagePath => "concentrated_knowledge.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "concentrated_knowledge_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        // 单人时引擎已把 target 补成自己；多人时是被投掷的队友 —— 升级的是他的牌。
        Player receiver = target!.Player ?? Owner;
        if (receiver.PlayerCombatState is not { } combatState) return Task.CompletedTask;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);

        foreach (CardModel card in combatState.AllCards)
        {
            if (card.IsUpgradable)
            {
                CardCmd.Upgrade(card);
            }
        }

        return Task.CompletedTask;
    }
}
