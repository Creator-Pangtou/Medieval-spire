using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 思索（Ponder）——罕见技能：**手牌中每有一张非黑色牌，获得 1 点能量**。升级 1 费 → 0 费。
///
/// 纯"变现"牌：把手里那些从别人那儿弄来的牌（随机应变/顺手牵羊/一掷千金/变装那一套）
/// 直接换成能量。手里外来牌越多越赚，所以它奖励的是"先铺场再收网"的打法。
///
/// ## 两个实现要点
///  · 能量走 **`PlayerCmd.GainEnergy`** —— 它会过 `Hook.ModifyEnergyGain`（"本回合无法获得能量"
///    那类效果能把它抹成 0，这是本体的既定语义）。**别**直接调 `PlayerCombatState.GainEnergy`，
///    那个绕过全部钩子。
///  · 判据是 **`!(card is ThiefCard)`** —— 与「技巧」的"非黑色"判据同一口径（见
///    <see cref="Powers.FinessePower.IsMyNonBlackCard"/> 的注释）；手牌本来就都是自己的，不用再判归属。
///
/// 描述里的 `{Energy:energyIcons()}` 需要一个 `EnergyVar` 才能渲染成能量图标（详见 `SleightOfHand`）。
/// </summary>
public sealed class Ponder : ThiefCard
{
    public Ponder()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        //只为描述服务：卡面里的 {Energy:energyIcons()} 必须挂在类型为 EnergyVar 的"Energy"变量上。
        new EnergyVar(1)
    ];

    /// <summary>卡面提到「非黑色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int nonBlack = PileType.Hand.GetPile(Owner).Cards.Count(card => CardUsability.IsNonBlack(card, Owner.Creature));

        if (nonBlack <= 0) return;

        await PlayerCmd.GainEnergy(nonBlack, Owner);
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
