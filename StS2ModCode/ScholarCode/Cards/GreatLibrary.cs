using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 大图书馆（Great Library）——**稀有法术技能**：0 费，固有 + 保留 + 消耗。
///
/// 效果全部 = 1 + 智慧：抽 1+智慧 张牌；给予所有敌人 1+智慧 层易伤与虚弱；
/// 获得 1+智慧 点能量。卡面里这些数字都是**蓝色**（受智慧影响）；
/// 能量写成「获得[blue]N[/blue]e」——数字蓝色、后面跟普通能量图标（2026-11-29 作者口径）。
/// </summary>
public sealed class GreatLibrary : ScholarCard
{
    /// <summary>
    /// 基础词条：法术 + 保留 + 消耗。**固有是升级才给的**（设计稿写的是「（固有）。保留。」，
    /// 小括号 = 升级后获得），见 <see cref="OnUpgrade"/>。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("DrawBase", 1m),
        new DynamicVar("VulnBase", 1m),
        new DynamicVar("WeakBase", 1m),
        new DynamicVar("EnergyBase", 1m),
        new WisdomScaledVar("CalculatedDraw", "DrawBase").WithMultiplier(WisdomMultiplier),
        new WisdomScaledVar("CalculatedVulnerable", "VulnBase").WithMultiplier(WisdomMultiplier),
        new WisdomScaledVar("CalculatedWeak", "WeakBase").WithMultiplier(WisdomMultiplier),
        new ScholarEnergyVar("CalculatedEnergy", "EnergyBase").WithMultiplier(WisdomMultiplier)
    ];

    /// <summary>
    /// 法术牌统一只挂「枯竭」（基类），不额外挂「智慧」；这里只补上描述里点名、
    /// 但引擎不会自动挂的易伤/虚弱。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromPower<VulnerablePower>(),
            HoverTipFactory.FromPower<WeakPower>()
        ]);

    public GreatLibrary()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        int draw = (int)((CalculatedVar)DynamicVars["CalculatedDraw"]).Calculate(null);
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }

        decimal vulnerable = ((CalculatedVar)DynamicVars["CalculatedVulnerable"]).Calculate(null);
        decimal weak = ((CalculatedVar)DynamicVars["CalculatedWeak"]).Calculate(null);
        foreach (Creature enemy in state.HittableEnemies.ToList())
        {
            if (!enemy.IsAlive) continue;
            if (vulnerable > 0m)
            {
                await PowerCmd.Apply<VulnerablePower>(
                    choiceContext, enemy, vulnerable, owner.Creature, this);
            }

            if (weak > 0m)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weak, owner.Creature, this);
            }
        }

        int energy = ((ScholarEnergyVar)DynamicVars["CalculatedEnergy"]).Amount;
        if (energy > 0)
        {
            await PlayerCmd.GainEnergy(energy, owner);
        }
    }

    /// <summary>升级**只加固有**——四个数值全都不变（设计稿没有给它们升级值）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
