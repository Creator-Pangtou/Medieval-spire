using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 探寻术（Divination）——普通攻击，**法术**：1 费。
/// 造成 6（9）点伤害；**从抽牌堆底的 3+智慧 张牌中选择一张，放入抽牌堆顶部**。
///
/// · 抽牌堆数组下标 0 = 顶部（引擎抽牌取 `Cards.First()`），所以"底部 N 张"取列表末尾 N 个；
/// · 选择走 `CardSelectCmd.FromSimpleGrid`（**多人同步**的通用选牌界面，
///   不要求卡在手牌/战斗牌堆之外——正好适合"从抽牌堆里挑一张"）；
/// · 放回顶部：`CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top)`。
/// </summary>
public sealed class Divination : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new CalculationExtraVar(1m),
        new DynamicVar("RevealBase", 3m),
        new WisdomScaledVar("CalculatedReveal", "RevealBase").WithMultiplier(WisdomMultiplier)
    ];

    public Divination()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        CardPile drawPile = PileType.Draw.GetPile(owner);
        if (drawPile.Cards.Count == 0) return;

        int reveal = Math.Max(1, (int)((CalculatedVar)DynamicVars["CalculatedReveal"]).Calculate(null));
        List<CardModel> bottom = drawPile.Cards
            .Skip(Math.Max(0, drawPile.Cards.Count - reveal))
            .ToList();

        LocString prompt = new("cards", Id.Entry + ".selectionScreenPrompt");
        CardModel? chosen = (await CardSelectCmd.FromSimpleGrid(
            choiceContext, bottom, owner, new CardSelectorPrefs(prompt, 1))).FirstOrDefault();
        if (chosen is null) return;

        await CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
