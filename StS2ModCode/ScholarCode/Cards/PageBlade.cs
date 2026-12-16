using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 书页快刀（Page Blade）——罕见攻击：1 费，
/// **每有 1 张其他手牌，造成 3（4）点伤害一次**（多段，每张手牌一段）。
///
/// 段数 = 打出时手牌中剩余的牌（这张牌已离手，不计自身）；0 张手牌不打。
/// 每一段单独结算（吃力量/易伤，按多段攻击处理）；升级只加每段伤害（3→4）。
///
/// 卡面照本体「扯碎」TearAsunder：**基础文案不含实时数字**，战斗中的实际段数用
/// `{InCombat:…|}` 条件括号追加（`（命中{CalculatedHits:diff()}次）`）——
/// 卡牌奖励 / 百科 / 牌组预览都不在战斗中，括号整段不显示
/// （2026-11-30 作者口径，与法力涌动/答卷/训诫/魔力药剂同一做法）。
/// 段数走 `CalculatedVar`，与 OnPlay 同源；手牌一变引擎刷新手牌时即更新。
/// </summary>
public sealed class PageBlade : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedHits").WithMultiplier(
            (card, _) => !card.IsCanonical && card.Owner is { } owner
                ? PileType.Hand.GetPile(owner).Cards.Count(c => c != card)
                : 0m)
    ];

    public PageBlade()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        int hits = (int)((CalculatedVar)DynamicVars["CalculatedHits"]).Calculate(null);
        if (hits <= 0) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .WithWaitBeforeHit(0.1f, 0.15f)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(1m);
}
