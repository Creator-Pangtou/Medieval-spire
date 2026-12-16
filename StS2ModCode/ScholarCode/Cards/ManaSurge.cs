using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 法力涌动（Mana Surge）——罕见攻击：2 费。
/// 对所有敌人造成 6（8）点伤害 2 次；
/// **本场战斗中每获得过一次枯竭，就额外造成 1 次伤害**（按获得次数，不按层数）。
/// （2026-11-29 作者重新设计：原「每有 1 点法力额外 1 段」改为按枯竭获得次数。）
///
/// 卡面照本体「扯碎」TearAsunder：
///   · 基础文案只写**原始版**（6(8) 伤害 2 次 + 规则说明），不含任何实时数字；
///   · 战斗中的实时总段数用 `{InCombat:…|}` 条件括号追加（`（命中{CalculatedHits:diff()}次）`）——
///     `InCombat` 由描述格式化按「战斗进行中 + 是战斗牌堆的牌」判定，
///     所以**卡牌奖励 / 百科 / 牌组预览都只看到原始版**（2026-11-30 作者口径：
///     奖励与百科必须显示原始版，只有局内卡面才显示次数增加）。
///   · 段数走 `CalculatedVar`（Hits=2 + CalculationExtra 1 × 本场获得次数），与 OnPlay 同源；
///     获得枯竭时 `DepletionPower` 会刷新本地手牌，数字实时更新。
/// ⚠️ 不要再改回 `AddExtraArgsToDescription` 注入：那条路在非战斗界面也会算数，
/// 且取 Owner 时极易踩 canonical 异常（见 [[sts2mod-canonical-model-owner]]）。
/// </summary>
public sealed class ManaSurge : ScholarCard
{
    private const int BaseHits = 2;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("Hits", BaseHits),
        // CalculatedVar 的默认取键路径会碰 DynamicVars["CalculationBase"]——显式补齐（照魔弹术）。
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new ManaSurgeHitsVar().WithMultiplier(
            (card, _) => !card.IsCanonical && card.Owner is { Creature: { } creature }
                ? DepletionPower.GainCountOf(creature)
                : 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]);

    public ManaSurge()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        int hits = (int)((CalculatedVar)DynamicVars["CalculatedHits"]).Calculate(null);
        if (hits <= 0) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .WithWaitBeforeHit(0.1f, 0.15f)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);

    /// <summary>
    /// 段数变量：基础取 <c>Hits</c>（固定 2 段），额外部分是每获得过一次枯竭 +1 段。
    /// 必须单独覆写基础取值——默认的 <c>CalculationBase</c> 是给伤害用的共享值（照魔弹术）。
    /// </summary>
    private sealed class ManaSurgeHitsVar : CalculatedVar
    {
        public ManaSurgeHitsVar()
            : base("CalculatedHits")
        {
        }

        protected override DynamicVar GetBaseVar()
            => ((CardModel)_owner!).DynamicVars["Hits"];
    }
}
