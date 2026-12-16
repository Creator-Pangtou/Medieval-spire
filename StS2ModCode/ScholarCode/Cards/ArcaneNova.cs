using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 奥术新星（Arcane Nova）——罕见攻击，**法术**：2 费。
/// **对所有敌人造成 8（11）点伤害。失去 1（2）+智慧 层枯竭。这张牌可以无视枯竭打出。**
///
/// "无视枯竭"走 ScholarCard.IgnoresDepletion（只放开枯竭锁定；透支结算照常）。
/// 失去枯竭在伤害之后结算（设计稿语序）；层数**受智慧影响**（设计稿里是蓝字 *1（2）*）：
/// 1（2）+ 智慧，卡面用 `[blue]{CalculatedDepletionLoss:diff()}[/blue]` 显示。
/// </summary>
public sealed class ArcaneNova : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new CalculationExtraVar(1m),
        new DynamicVar("DepletionLossBase", 1m),
        new WisdomScaledVar("CalculatedDepletionLoss", "DepletionLossBase").WithMultiplier(WisdomMultiplier)
    ];

    public ArcaneNova()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    public override bool IgnoresDepletion => true;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(state)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (owner.Creature.GetPower<DepletionPower>() is not { Amount: > 0 } depletion) return;

        decimal loss = Math.Min(
            ((CalculatedVar)DynamicVars["CalculatedDepletionLoss"]).Calculate(null),
            depletion.Amount);
        if (loss <= 0m) return;

        await PowerCmd.Apply<DepletionPower>(
            choiceContext, owner.Creature, -loss, owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["DepletionLossBase"].UpgradeValueBy(1m);
    }

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
