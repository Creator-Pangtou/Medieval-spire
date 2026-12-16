using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔力药剂（Mana Draught）——罕见技能：1（0）费。
/// **手牌中每有一张法术牌，获得 e（能量）。获得 1 层枯竭。**
/// （2026-11-24 设计稿由"法力"改为"能量"；2026-12-02 作者新增「获得 1 层枯竭」，
///   枯竭是**独立条款**：手牌里没有法术牌也照样获得。）
///
/// 计数时这张牌已经离手（进 Play 堆），所以只数剩下的手牌。
/// 卡面照本体「扯碎」TearAsunder：**基础文案不含实时数字**，战斗中的当前值用
/// `{InCombat:…|}` 条件括号追加（`（当前{CalculatedSpells:diff()}）`）——
/// 卡牌奖励 / 百科 / 牌组预览都不在战斗中，括号整段不显示，只看到原始版
/// （2026-11-30 作者口径，与法力涌动/答卷同一做法）。
/// 张数走 `CalculatedVar`，与 OnPlay 同源；手牌一变（出牌/抽牌）引擎刷新手牌时即更新。
/// </summary>
public sealed class ManaDraught : ScholarCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Spell),
            HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)
        ]);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedSpells").WithMultiplier(
            (card, _) => !card.IsCanonical && card.Owner is { } owner ? SpellCount(owner) : 0m)
    ];

    public ManaDraught()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int spells = SpellCount(owner);
        if (spells > 0)
        {
            // 每张手牌中的法术牌 = 1 点能量（不是法力）。
            await PlayerCmd.GainEnergy(spells, owner);
        }

        //2026-12-02 作者新增：获得 1 层枯竭（独立条款，不论手牌里有没有法术牌）。
        await PowerCmd.Apply<DepletionPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);

    /// <summary>手牌里的法术牌张数（这张牌自己不是法术，不会被算进去）。</summary>
    private static int SpellCount(Player owner)
        => PileType.Hand.GetPile(owner).Cards.Count(SpellRules.IsSpell);
}
