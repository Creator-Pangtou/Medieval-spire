using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 暗藏危机（Hidden Danger）—— 普通攻击：**对所有敌人**造成 3 点伤害，并将 1（2）张袖箭放入手牌。
///
/// ⚠️ 注意升级口径：设计稿写的是 `将1（2）张袖箭`，**伤害那半边的 3 没有括号** ——
/// 所以升级只加袖箭张数，伤害始终是 3。
///
/// 袖箭是"对所有敌人造成 3（4）点"的 0 费工具，**升级版袖箭不在这张牌的升级收益里**
/// （只有"本卡升级后加入的牌才是升级版"那类牌——随机应变/一掷千金——才有这个口径）。
/// </summary>
public sealed class HiddenDanger : ThiefCard
{
    /// <summary>放入手牌的袖箭张数：基础 1，升级 2（设计稿的 `1（2）`）。</summary>
    private const string DartsKey = "Darts";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new DynamicVar(DartsKey, 1m)
    ];

    /// <summary>卡面提到「袖箭」→ 挂上那张牌的悬停预览。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SleeveDart>()
    ];

    public HiddenDanger()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await ThiefTool.CreateToolsInHand<SleeveDart>(Owner, DynamicVars[DartsKey].IntValue, combatState);
    }

    /// <summary>升级：袖箭 1 → 2 张（设计稿的 `（2）`）。伤害仍是 3。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[DartsKey].UpgradeValueBy(1m);
    }
}
