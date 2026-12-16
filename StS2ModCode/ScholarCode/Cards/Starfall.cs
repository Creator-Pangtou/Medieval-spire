using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Vfx;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 陨星术（Starfall）——稀有攻击，**法术**：4 费。
/// 对所有敌人造成 10（13）+智慧 点伤害；
/// **在接下来的 2+智慧 个回合开始时，对所有敌人造成同样的伤害。**
///
/// 参考本体「坚韧之环」ToricToughness 的做法（2026-11-29 设计稿）：
///   · 打出后施加 <see cref="StarfallPower"/>，**层数 = 回合数**（2 + 智慧）；
///   · power 的**伤害单独存**（`SetDamage`）——因为 Amount 被回合数占用；
///   · 智慧**同时**提升回合数与伤害（同一套 `CalculationExtra × 智慧`）。
/// 延迟伤害**吃力量**（作者 2026-11-29：「就像坚韧之环吃敏捷一样」）：
/// 打出时把“此刻的伤害”用 `Hook.ModifyDamage`（Move，无目标）算一遍再存——
/// 力量/精进这类不看目标的加成都会算进去（与卡面 `{CalculatedDamage:diff()}`
/// 在手牌里的预览口径一致）；易伤等要看目标的修正在延迟伤害里不参与。
/// 存好之后按 `DamageVar(Unpowered)` 固定发放，后续回合不再重算。
/// </summary>
public sealed class Starfall : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(10m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(WisdomMultiplier),
        new CalculationExtraVar(1m),
        new DynamicVar("Turns", 2m),
        new WisdomScaledVar("CalculatedTurns", "Turns").WithMultiplier(WisdomMultiplier)
    ];

    public Starfall()
        : base(4, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;
        if (Owner is not { } owner) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithAttackerAnim("Attack", 0f)
            .AfterAttackerAnim(() => StarfallVfx.RainAsync(combatState.HittableEnemies, owner.Character.AttackAnimDelay))
            .Execute(choiceContext);

        int turns = Math.Max(1, (int)((CalculatedVar)DynamicVars["CalculatedTurns"]).Calculate(null));

        // 与卡面同源：把"此刻的伤害"过一遍伤害钩子（Move、无目标）——力量/精进等
        // 不看目标的加成算进去；易伤这类要看目标的修正不参与（延迟伤害不认目标）。
        decimal raw = ((CalculatedVar)DynamicVars["CalculatedDamage"]).Calculate(null);
        decimal damage = Hook.ModifyDamage(
            owner.RunState, combatState, null, owner.Creature, raw,
            ValueProp.Move, this, cardPlay, ModifyDamageHookType.All,
            CardPreviewMode.None, out _);

        StarfallPower? power = await PowerCmd.Apply<StarfallPower>(
            choiceContext, owner.Creature, turns, owner.Creature, this);
        power?.SetDamage(Math.Max(0m, damage));
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(3m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
