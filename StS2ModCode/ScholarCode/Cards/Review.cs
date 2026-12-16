using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 复习（Review）——罕见技能，**法术**：0 费，**随机将 2 张弃牌堆中的牌加入手牌**。
/// （2026-11-29 作者改：1 费 → 0 费、加**法术**词条；升级不再 +1 张，
/// 而是把 2 变成**蓝色**——受智慧影响，变成 2 + 智慧 张。）
///
/// 随机抽取走 `Rng.CombatCardSelection`（与本体随机选牌类效果同一条流，多人一致）；
/// 弃牌堆不足时能拿多少拿多少。
/// 升级只切 `IsUpgraded`（乘数函数据此决定吃不吃智慧），不需要额外的 OnUpgrade 数值。
/// </summary>
public sealed class Review : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("CardsBase", 2m),
        new WisdomScaledVar("CalculatedCards", "CardsBase").WithMultiplier(CardsMultiplier)
    ];

    public Review()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        CardPile discard = PileType.Discard.GetPile(owner);
        int count = Math.Min(
            (int)((CalculatedVar)DynamicVars["CalculatedCards"]).Calculate(null),
            discard.Cards.Count);
        if (count <= 0) return;

        List<CardModel> candidates = discard.Cards.ToList();
        for (int i = 0; i < count; i++)
        {
            CardModel? card = owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (card is null) break;

            candidates.Remove(card);
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    /// <summary>升级前不吃智慧（白 2）；升级后 2 变蓝 = 2 + 智慧。</summary>
    private static decimal CardsMultiplier(CardModel card, Creature? _)
        => card.IsCanonical || !card.IsUpgraded ? 0m : WisdomOf(card);

    /// <summary>
    /// 张数文字：升级前白字 2，升级后**蓝色**（受智慧标记）的 2 + 智慧。
    ///
    /// 为什么不用 `{IfUpgraded}`：引擎在「升级预览 / 百科升级视图」里会给 A 分支整体套
    /// `[green]...[/green]`，而本游戏的自定义富文本效果按注册顺序处理（blue 在前、green 在后），
    /// 里面的 `[blue]` 会被绿色盖掉——百科里升级后的 2 显示为绿（2026-11-29 作者报）。
    /// 这里直接按 `IsUpgraded` 注入成品 BBCode，绕开绿色包裹。
    /// </summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);

        int count = (int)((CalculatedVar)DynamicVars["CalculatedCards"]).Calculate(null);
        description.Add("CountText", IsUpgraded ? $"[blue]{count}[/blue]" : count.ToString());
    }
}
