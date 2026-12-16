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
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 积累经验（Accumulated Experience）——稀有技能：1 费，**保留 + 消耗**，升级添加**固有**。
/// **获得 2 点格挡 3 次**（2026-11-25 作者改：原「获得 8 点格挡」）。
/// **守藏**：获得 2 点格挡，且这张牌**在本场战斗中获得的格挡 +1**（可无限累积）。
///
/// 累积口径（设计稿 2026-11-23 的注释）：那个 +1 **同时作用于两条路**——
///   · 打出时**每段**格挡 = 2 + 累积值（三段各结算一次 `GainBlock`，所以"获得格挡"类钩子会触发三次）；
///   · 守藏触发时获得的格挡 = 2 + 累积值；
/// 每次守藏**先结算、再 +1**，所以第 1 次守藏拿 2、第 2 次拿 3、第 3 次拿 4……
/// （"每回合结束因守藏获得的格挡会越来越多"）。
///
/// ⚠️ 卡面数值**全部走 CalculatedVar**（`{CalculatedBlock}` / `{CalculatedHoardBlock}`），
/// 文案里绝不能写死"2 点格挡"——累积值会让实际数值一直涨（作者 2026-11-25 专门强调）。
///
/// 状态存在卡上的普通字段里：战斗克隆每场新建、这张牌是消耗牌（打出后仍留在消耗堆），
/// 所以整场战斗内累积值不会丢；跨战斗自然归零，不需要 SavedProperty。
/// </summary>
public sealed class AccumulateExperience : ScholarCard
{
    /// <summary>打出时的格挡段数（设计稿：「获得 2 点格挡 3 次」）。</summary>
    private const int BlockHits = 3;

    /// <summary>本场战斗里因为守藏累积的额外格挡（每次被保留 +1）。</summary>
    private int _blockBonus;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust, ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(2m),
        new CalculationExtraVar(1m),
        new CalculatedBlockVar(ValueProp.Move).WithMultiplier(BonusOf),
        new DynamicVar("HoardBase", 2m),
        new BonusScaledVar("CalculatedHoardBlock", "HoardBase").WithMultiplier(BonusOf)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public AccumulateExperience()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        decimal perHit = ((CalculatedVar)DynamicVars["CalculatedBlock"]).Calculate(null);
        if (perHit <= 0m) return;

        for (int i = 0; i < BlockHits; i++)
        {
            //第一段正常节奏、后两段 fast（本体 After Image / Barnacled Pipe 那种"连续小额格挡"的写法）。
            await CreatureCmd.GainBlock(owner.Creature, perHit, ValueProp.Move, cardPlay, fast: i > 0);
        }
    }

    /// <summary>升级只添加「固有」（设计稿：保留。（固有）获得8点格挡……）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);

    /// <summary>守藏：先按当前累积值给格挡，再让累积值 +1（下次更多）。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;

        decimal gain = DynamicVars["HoardBase"].BaseValue + _blockBonus;
        if (gain > 0m)
        {
            //非出牌时机：补上附魔修正（轻捷等），敏捷由 GainBlock 自己结算。
            await GainBlockWithCardEnchantAsync(owner.Creature, gain);
        }

        _blockBonus += 1;
    }

    /// <summary>本场累积值（典范模型/别的卡实例一律 0）。</summary>
    private static decimal BonusOf(CardModel card, Creature? _)
        => card.IsCanonical || card is not AccumulateExperience self ? 0m : self._blockBonus;

    /// <summary>「基础值 + 累积值」的现算变量：基础值取指定键（守藏那条不能用共享的 CalculationBase）。</summary>
    private sealed class BonusScaledVar : CalculatedVar
    {
        private readonly string _baseVarName;

        public BonusScaledVar(string name, string baseVarName)
            : base(name)
        {
            _baseVarName = baseVarName;
        }

        protected override DynamicVar GetBaseVar()
            => ((CardModel)_owner!).DynamicVars[_baseVarName];
    }
}
