using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

using MedievalSpire.CardEffects;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 点金术（Midas Touch）——稀有攻击，**法术**：3 费，造成 20（25）点伤害，消耗。
/// **斩杀时，获得溢出伤害 ×（1 + 智慧）倍的金币。**
/// （2026-12-05 作者改版：伤害不再吃智慧；智慧改为放大溢出伤害的金币倍率，蓝字 *1+智慧*。）
///
/// 斩杀判定照本体「贪婪之手」（HandOfGreed）：先确认目标的死亡可触发斩杀类效果
/// （`ShouldOwnerDeathTriggerFatal`），再看攻击结果里有没有 `WasTargetKilled`；
/// 金币数 = 所有命中段 `OverkillDamage` 之和 × 倍率。
/// </summary>
public sealed class MidasTouch : ScholarCard
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move),
        new CalculationExtraVar(1m),
        new DynamicVar("GoldMultiplierBase", 1m),
        new WisdomScaledVar("CalculatedGoldMultiplier", "GoldMultiplierBase").WithMultiplier(WisdomMultiplier)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.Static(StaticHoverTip.Fatal)]);

    public MidasTouch()
        : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner) return;

        bool shouldTriggerFatal = target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        Godot.Vector2? impact = null;
        var attackCommand = await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .Volley(Motif.Gild, remember: p => impact = p)
            .Execute(choiceContext);

        if (!shouldTriggerFatal) return;

        List<DamageResult> results = attackCommand.Results.SelectMany(r => r).ToList();
        if (!results.Any(r => r.WasTargetKilled)) return;

        int overkill = results.Sum(r => r.OverkillDamage);
        if (overkill <= 0) return;

        int multiplier = (int)((CalculatedVar)DynamicVars["CalculatedGoldMultiplier"]).Calculate(null);
        if (multiplier <= 0) multiplier = 1;

        decimal beforeGold = owner.Gold;
        // GainGold already plays the local gold sound, as on HandOfGreed.
        await PlayerCmd.GainGold(overkill * multiplier, owner);
        CombatFlourish.Payout(impact, owner.Creature, owner.Gold - beforeGold);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(5m);

    /// <summary>卡面金币倍率：蓝色（受智慧影响），升级预览里也保持蓝字。</summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);

        int multiplier = (int)((CalculatedVar)DynamicVars["CalculatedGoldMultiplier"]).Calculate(null);
        description.Add("GoldMultiplierText", $"[blue]{multiplier}[/blue]");
    }

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
