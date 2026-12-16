using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Vfx;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 硬币射击（Coin Shot）—— 稀有攻击：1 费，造成 10 点伤害 1 次；
/// **每拥有 120（80）金币，额外造成 1 次伤害**（段数 = 1 + ⌊金币 / 每档⌋）。
///
/// ## 段数走 CalculatedVar：卡面必须显示"打几次"
/// 范本 = 本工程的「暗影打击」/「狂想曲」（本体 Barrage 的 CalculatedHits 写法）：
///  · `CalculationBaseVar(1)` 基础 1 次 + `CalculationExtraVar(1)` 每档 +1 次
///    + `CalculatedVar("CalculatedHits").WithMultiplier(...)` 现算份数；
///  · 卡面 `{CalculatedHits:diff()}` 每次重绘都会重新调用那个乘数函数 → 金币一变 / 升级预览，
///    卡面的次数立刻跟着变；
///  · `OnPlay` 读**同一个来源**（`DynamicVars[...].Calculate(...)`），显示与结算永远不走岔。
///
/// ⚠️ **`CalculationBaseVar` + `CalculationExtraVar` 是硬性配套**（少一个就 `KeyNotFoundException`，
/// 百科整片空白，2026-10-06 实机炸过）——见「暗影打击」的注释。
/// ⚠️ `WithMultiplier` 的函数必须是**静态的**（引擎会检查委托 Target），只能走参数里的 `card`，
/// 不能捕获 `this`；每档金币用 `card.IsUpgraded` 现判（升级 120 → 80）。
/// ⚠️ 非战斗（卡牌百科）时 `card.Owner` 拿不到金币 → 乘数按 0 算，卡面显示 1 次（本体既定行为）。
///
/// 升级只改"每档金币"（120 → 80），单次伤害固定 10 —— 所以 `OnUpgrade` 没有可改的数值变量，
/// 升级效果由 <see cref="StepsFor"/> 读 `card.IsUpgraded` 生效。
/// </summary>
public sealed class CoinShot : ThiefCard
{
    /// <summary>单次伤害：固定 10，不随升级变化。</summary>
    private const decimal DamagePerHit = 10m;

    /// <summary>每档金币：基础 120，升级 80（设计稿的 `120（80）`）。</summary>
    private const int GoldPerStep = 120;
    private const int GoldPerStepUpgraded = 80;

    /// <summary>段数安全上限（金币再多也不会把 WithHitCount 撑爆）。</summary>
    private const int MaxSteps = 99;

    /// <summary>段数的 DynamicVar 键（卡面 `{CalculatedHits:diff()}` 取的就是它）。</summary>
    private const string CalculatedHitsKey = "CalculatedHits";

    public CoinShot()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(DamagePerHit, ValueProp.Move),
        //⚠️ 这两条配套变量不能省（`CalculatedVar` 的公式 = Base + Extra × 乘数）。
        new CalculationBaseVar(1m),      // 基础 1 次
        new CalculationExtraVar(1m),     // 每档金币 +1 次
        new CalculatedVar(CalculatedHitsKey).WithMultiplier(
            (CardModel card, Creature? _) => (decimal)StepsFor(card))
    ];

    /// <summary>当前金币够几档（夹到 <see cref="MaxSteps"/>）——即"额外"的次数。</summary>
    private static int StepsFor(CardModel card)
    {
        int step = card.IsUpgraded ? GoldPerStepUpgraded : GoldPerStep;
        int gold = card.Owner?.Gold ?? 0;

        return Math.Clamp(gold / step, 0, MaxSteps);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //段数与卡面同源（见类注释）。
        int hits = (int)((CalculatedVar)DynamicVars[CalculatedHitsKey]).Calculate(cardPlay.Target);

        using var coins = new CoinShotVfx(Owner.Creature, target, hits);
        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .Targeting(target)
            .WithAttackerAnim("Attack", .18f).OnlyPlayAnimOnce()
            .BeforeDamage(coins.NextHit)
            .Execute(choiceContext);
    }

    /// <summary>
    /// 升级：每档金币 120 → 80（设计稿的 `120（80）`）。
    /// 单次伤害与段数公式都不动 —— 升级改的是"多容易多打一次"，不是伤害本身。
    /// </summary>
    protected override void OnUpgrade()
    {
        //没有可升的数值变量（每档金币写在常量里、段数在 lambda 里现读 IsUpgraded）；
        //升级效果由 StepsFor 读 IsUpgraded 生效。
    }
}
