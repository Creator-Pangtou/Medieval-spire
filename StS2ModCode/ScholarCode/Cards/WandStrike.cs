using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔杖重击（Wand Bash）——普通攻击：2 费，造成 13（16）点伤害。
/// （英文名**不能带 Strike**：这张牌没有 `CardTag.Strike`，名字带 Strike 会误导玩家；类名/ID 不变。）
/// **拥有枯竭时，这张牌的伤害翻倍。**
///
/// 翻倍用 <see cref="CalculatedDamageVar"/>：合计 = CalculationBase + ExtraDamage × 倍率，
/// 倍率 = 有枯竭 ? 1 : 0（ExtraDamage 与基础值同值，所以是 ×2）。
/// 卡面数字会随枯竭状态实时变化（26/32），打出时用的是同一份计算。
/// </summary>
public sealed class WandStrike : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(13m),
        new ExtraDamageVar(13m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(DoubleWhenDepleted)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]);

    public WandStrike()
        : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.CalculationBase.UpgradeValueBy(3m);
        DynamicVars.ExtraDamage.UpgradeValueBy(3m);
    }

    private static decimal DoubleWhenDepleted(CardModel card, Creature? _)
    {
        if (card.IsCanonical) return 0m;
        return card.Owner?.Creature?.GetPower<DepletionPower>() is { Amount: > 0 } ? 1m : 0m;
    }
}
