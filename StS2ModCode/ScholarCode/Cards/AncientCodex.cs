using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 古籍（Ancient Codex）——普通攻击：3 费，**保留**，造成 24（32）点伤害。
/// **守藏**：这张牌获得**虚无**，并且这张牌的**耗能减少 1**（每次守藏叠加，最低 0）。
///
/// 获得虚无的时点是本回合弃牌前（守藏在 BeforeFlush 结算）；
/// 从下个回合起，虚无会在回合末的消耗阶段（早于守藏触发）把它烧掉——
/// 所以自然回合下这张牌**最多触发一次守藏**；但「保养藏书」等主动触发手段可以
/// 在一回合内多次触发，减费会继续叠加。
/// 减费走 `EnergyCost.AddThisCombat(-1)`（本地、跨回合、战斗结束随克隆丢弃），
/// 改完手动 `InvokeEnergyCostChanged()` 刷新手牌里的费用数字。
/// </summary>
public sealed class AncientCodex : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(24m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard),
            HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
        ]);

    public AncientCodex()
        : base(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(8m);

    protected override Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        AddKeyword(CardKeyword.Ethereal);
        EnergyCost.AddThisCombat(-1);
        InvokeEnergyCostChanged();
        return Task.CompletedTask;
    }
}
