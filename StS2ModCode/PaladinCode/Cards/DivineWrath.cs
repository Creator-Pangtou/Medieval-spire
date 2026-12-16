using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Vfx;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神圣打击（Divine Strike，内部类名/entry 仍为 DivineWrath/DIVINE_WRATH，只改显示名）——
/// 稀有攻击：8 费，造成 75 点伤害；每当你的荣耀层数变化，本牌耗能 -1；保留（升级后获得），消耗。
///
/// 耗能减免记录在本战斗克隆的 SavedProperty 上（`StS2Mod_DivineStrikeCostReduction`），
/// 由 `AfterPowerAmountChanged` 监听 GloryPower 的每次变化；`TryModifyEnergyCostInCombat`
/// 参与卡面/费用的统一计算，所以手牌里的数字和商店/预览一致。
/// </summary>
public sealed class DivineWrath : PaladinCard
{
    /// <summary>中文名里有「打击」→ 带 Strike 标签，和打击/坚定打击一致。</summary>
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(75m, ValueProp.Move),
        new EnergyVar(1)
    ];

    private int _costReduction;

    /// <summary>本场战斗累积的耗能减免（每个荣耀变化事件 -1）。</summary>
    [SavedProperty]
    public int StS2Mod_DivineStrikeCostReduction
    {
        get => _costReduction;
        set
        {
            AssertMutable();
            _costReduction = value;
        }
    }

    public DivineWrath()
        : base(8, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        // 只认自己的荣耀；战斗克隆记账，牌组本体卡不参与（避免双计数）。
        if (power is GloryPower glory
            && glory.Owner == Owner.Creature
            && amount != 0m
            && Pile?.Type != PileType.Deck)
        {
            StS2Mod_DivineStrikeCostReduction++;
        }

        return Task.CompletedTask;
    }

    public override bool TryModifyEnergyCostInCombat(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this) return false;

        decimal reduced = Math.Max(0m, originalCost - StS2Mod_DivineStrikeCostReduction);
        if (reduced == originalCost) return false;

        modifiedCost = reduced;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        var attack = Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithAttackerAnim("Attack", DivineVerdictVfx.Impact);
        if (!DivineVerdictVfx.TryPlay(target))
            attack.WithHitFx("vfx/vfx_attack_blunt");
        await attack.Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

