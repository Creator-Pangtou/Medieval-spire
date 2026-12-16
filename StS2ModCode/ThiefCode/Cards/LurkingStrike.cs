using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.ThiefShade.Entry;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 潜伏一击（Lurking Blow）—— 罕见攻击：**6 费**，造成 20（27）点伤害；
/// **本场战斗中每打出过一张非黑色牌，这张牌的耗能就减 1**。
///
/// ## 它是一张"攒够了才打得出"的牌
/// 6 费意味着裸打几乎不可能；而打出 6 张非黑色牌之后它就是 0 费 —— 所以它是"外来牌体系"的
/// 收尾技：随机应变/顺手牵羊/一掷千金那一套打得越多，这张越快能用。
/// 配合先古牌「夜之化身」（所有牌都视为非黑色），连本家牌都开始给它充能。
///
/// ## 计数放在卡自己的字段里
/// "每打出过一张非黑色牌"是**本场战斗**的账，而卡是战斗副本、每场战斗自动重建 ——
/// 所以一个 `int` 字段就够（不需要 power，也不需要写存档）。
/// 判据走 **`CardUsability.IsNonBlack`**（与「技巧」「思索」「翻找」同一条），所以夜之化身会自动生效。
///
/// ⚠️ 两条守卫：只数**自己**打的牌（多人下队友打牌不算）；只数**战斗牌堆里的副本**
/// （牌组原牌也收得到广播，改它没意义，见「九面骰」的同款守卫）。
///
/// ## 减费走 `TryModifyEnergyCostInCombat`
/// 这是本体给"费用随状态变化"的钩子（`(card, originalCost, out modifiedCost)`），
/// **卡面显示的也是它**，所以费用数字会自动跟着变。夹到 **0 以上**（费用不能为负）；
/// 传 `card != this` 时直接返回 false —— 该钩子对每张牌都会问一遍。
/// </summary>
public sealed class LurkingStrike : ThiefCard
{
    /// <summary>本场战斗里自己打出过的非黑色牌数（见类注释）。</summary>
    private int _nonBlackPlayed;

    public LurkingStrike()
        : base(6, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move),
        //⚠️ 这个变量**只为描述服务**：卡面文案里的 `{Energy:energyIcons()}` 必须挂在一个类型为
        //  `EnergyVar` 的 "Energy" 变量上才会渲染成能量图标 —— 少了它，卡面会把占位符**原样印出来**
        //  （作者 2026-10-11 实机踩到："描述是代码"）。减费量恒为 1，所以这里固定 1、不随升级变。
        new EnergyVar(1)
    ];

    /// <summary>卡面提到「非黑色」→ 挂术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //基类负责"预谋牌标记"（本卡没有该关键词，但覆写时必须照调）。
        await base.AfterCardPlayed(choiceContext, cardPlay);

        if (cardPlay?.Card is not { } card) return;
        if (card.Owner != Owner) return;                                  //只数自己打的牌
        if (Pile is not { } pile || !pile.IsCombatPile) return;           //牌组原牌不参与
        if (!CardUsability.IsNonBlack(card, Owner.Creature)) return;

        _nonBlackPlayed++;
    }

    /// <summary>本场每打出一张非黑色牌，耗能 −1（夹在 0 以上）。卡面显示也走这里。</summary>
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this) return false;

        modifiedCost = Math.Max(0m, originalCost - _nonBlackPlayed);
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithCastEffect(Fx.Play, Fx.Hit, target)
            .Execute(choiceContext);
    }

    /// <summary>升级：伤害 20 → 27（设计稿的 `20（27）`）。减费口径不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(7m);
    }
}
