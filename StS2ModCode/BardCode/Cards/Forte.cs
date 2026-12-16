using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 强音（Forte）——6 费攻击（普通）。保留。
/// 造成 20（30）点伤害。触发升调时，这张牌的耗能减少 2。
///
/// 「触发升调时」= **任何**来源的升调都算（任意一张牌达成升调条件即可），
/// 减费**本场战斗永久**且**可叠加**（6 → 4 → 2 → 0）。配合「保留」，
/// 设计意图就是攥在手里、靠连续升调把它养到能打的费用。
/// 配合合奏形态时，一次升调会广播 MelodyTicks 次 → 一次减 4 甚至 6 费。
///
/// 监听走 <see cref="BardCard.OnMelodyTriggered"/>——那是全场旋律触发的广播，
/// 覆盖手牌/抽牌堆/弃牌堆/消耗堆（见 MelodyHelper.BroadcastMelodyTriggered），
/// 所以它待在手里也收得到。
///
/// 用 AddThisCombat 而不是 AddThisTurn：设计上就是**跨回合累积**的（保留 + 攒费），
/// 这点与「桥段」正好相反——桥段要的是本回合内反复打出才涨价，必须用 AddThisTurn。
/// 费用本身有 Math.Max(..., 0) 保底，叠到负数会自然停在 0。
///
/// 它**不拥有**升调关键词：本体的关键词会让卡框在条件成立时亮橙环，
/// 而这张牌自己不产生升调效果，只是监听别人的——所以只挂 hover。
/// </summary>
public sealed class Forte : BardCard
{
    /// <summary>每次升调减多少费（设计稿里的 `ee`）。</summary>
    private const int CostDrop = 2;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Upbeat)
    ];

    public Forte()
        : base(6, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>任何来源触发升调时，自己的费用永久 -2。</summary>
    public override Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword)
    {
        if (keyword != BardKeywords.Upbeat) return Task.CompletedTask;

        EnergyCost.AddThisCombat(-CostDrop);

        //AddThisCombat 只写数据、不发事件，卡面数字得手动刷（与桥段/变调同一套做法）。
        NCard.FindOnTable(this)?.PlayRandomizeCostAnim();
        return Task.CompletedTask;
    }

    /// <summary>升级：伤害 20 → 30。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(10m);
    }
}
