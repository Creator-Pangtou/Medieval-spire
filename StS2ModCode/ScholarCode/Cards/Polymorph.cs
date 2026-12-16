using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 变形术（Polymorph）——稀有技能，**法术**：4（3）费（费用受智慧影响），消耗。
/// **随机使 1 + 智慧 名敌人的攻击意图伤害变为 1。**
/// （2026-12-05 作者改版：从"指定一名敌人"改为"随机目标"，数量受智慧影响；
///  目标**优先**挑攻击意图的敌人，不够再随机补其他敌人。）
///
/// · 不再限制"只能对攻击意图的敌人使用"（旧补丁已删除）；
/// · 随机选敌走 `RunState.Rng.CombatTargets`，逐个 `NextItem` 且不放回——多人同一条流；
/// · **不影响段数**：多段攻击每段各被压到 1（3×6 → 3×1）；
/// · 持续到该敌人行动回合结束（<see cref="PolymorphPower"/>）。
/// </summary>
public sealed class Polymorph : ScholarCard
{
    public override bool WisdomAffectsCost => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("TargetsBase", 1m),
        new WisdomScaledVar("CalculatedTargets", "TargetsBase").WithMultiplier(WisdomMultiplier)
    ];

    public Polymorph()
        : base(4, CardType.Skill, CardRarity.Rare, TargetType.RandomEnemy)
    {
    }

    /// <summary>费用 = 原费用 − 智慧，最低 0（与炎爆术同款）。</summary>
    public override bool TryModifyEnergyCostInCombat(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this) return false;

        decimal wisdom = WisdomOf(this);
        if (wisdom <= 0m) return false;

        decimal reduced = Math.Max(0m, originalCost - wisdom);
        if (reduced == originalCost) return false;

        modifiedCost = reduced;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        int count = (int)((CalculatedVar)DynamicVars["CalculatedTargets"]).Calculate(null);
        if (count <= 0) return;

        List<Creature> pool = state.HittableEnemies.Where(c => c.IsAlive).ToList();
        if (pool.Count == 0) return;

        // 优先攻击意图：先从"攻击意图"的敌人里随机抽，数量不够再从其余敌人里随机补。
        List<Creature> attackers = pool
            .Where(c => c.Monster is { IntendsToAttack: true })
            .ToList();
        List<Creature> others = pool
            .Where(c => !attackers.Contains(c))
            .ToList();

        var rng = owner.RunState.Rng.CombatTargets;
        List<Creature> targets = new();

        void Pick(List<Creature> candidates, int n)
        {
            for (int i = 0; i < n && candidates.Count > 0; i++)
            {
                Creature? pick = rng.NextItem(candidates);
                if (pick is null) break;
                candidates.Remove(pick);
                targets.Add(pick);
            }
        }

        Pick(attackers, count);
        Pick(others, count - targets.Count);

        foreach (Creature target in targets)
        {
            await PowerCmd.Apply<PolymorphPower>(
                choiceContext, target, 1m, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
