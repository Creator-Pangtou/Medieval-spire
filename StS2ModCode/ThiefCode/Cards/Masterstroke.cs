using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 出神入化（Masterstroke）——罕见能力：**获得 2（3）点技巧**。
///
/// 卡是壳，逻辑在 <see cref="FinessePower"/>：技巧让**非黑色牌**造成的伤害与获得的格挡
/// 各 +N（加算）。它与「预谋」是两条独立的养线 —— 预谋强化盗贼自己的攻击（乘法），
/// 技巧强化从别人那儿弄来的牌（加算），刚好配合随机应变 / 顺手牵羊 / 一掷千金那套打法。
/// </summary>
public sealed class Masterstroke : ThiefCard
{
    /// <summary>描述里 <c>{Finesse}</c> 占位符的名字。</summary>
    private const string FinesseKey = "Finesse";

    public Masterstroke()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(FinesseKey, 2m)
    ];

    /// <summary>「技巧」是自定义关键词 → 卡面 hover 得自己挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Finesse)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FinessePower>(
            choiceContext, Owner.Creature, DynamicVars[FinesseKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：技巧 2 → 3（设计稿的 `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[FinesseKey].UpgradeValueBy(1m);
    }
}
