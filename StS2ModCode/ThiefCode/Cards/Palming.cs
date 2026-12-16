using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 出千（Palming）—— 普通攻击：造成 6（8）点伤害，并将 1（2）张**灌铅骰子**放入手牌。
///
/// 与「暗藏危机」是同一个模子（那家伙发袖箭、这张发灌铅骰子），差别只在给的工具与目标类型：
/// 暗藏危机打全体、这张打单体。
///
/// 灌铅骰子是 0 费的"获得格挡 2 次"，所以这张牌兼有"打点伤害 + 补两段格挡"的攻防一体属性 ——
/// 而它是**攻击牌**，打出会清空预谋值，别在攒势的回合随手打。
/// </summary>
public sealed class Palming : ThiefCard
{
    /// <summary>放入手牌的灌铅骰子张数：基础 1，升级 2（设计稿的 `1（2）`）。</summary>
    private const string DiceKey = "Dice";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar(DiceKey, 1m)
    ];

    /// <summary>卡面提到「灌铅骰子」→ 挂上那张工具的悬停预览。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LoadedDie>()
    ];

    public Palming()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.Creature.CombatState is not { } combatState) return;
        await ThiefTool.CreateToolsInHand<LoadedDie>(Owner, DynamicVars[DiceKey].IntValue, combatState);
    }

    /// <summary>升级：伤害 6 → 8、骰子 1 → 2 张（设计稿的 `6（8）` 与 `1（2）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars[DiceKey].UpgradeValueBy(1m);
    }
}
