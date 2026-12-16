using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 泛音（Overtone）——1 费攻击（普通）。
/// 造成 5（7）点伤害。升调、降调、落幕：造成 5（7）点伤害。
///
/// 三个关键词**各自独立计数**：每成立一个就多打一次。
/// 升调与降调数学上互斥（严格大于/严格小于），所以基础最多成立 2 个
/// （「升或降」+「落幕」）→ 最多多打 2 次；再叠合奏形态则每个各触发多次。
///
/// **成立的那些都要分别广播**给联动牌（余音绕梁、手鼓这类都靠这条广播），
/// 所以这里不用 TriggerUpbeat 那三个包装（它们只认一个关键词），改用 BroadcastMelody 逐个广播。
///
/// 手牌提示天然也是并存的：边框色（橙=升调 / 蓝=降调，互斥取一个）和落幕的紫色呼吸环
/// 是两个独立判定，能同时亮。
/// </summary>
public sealed class Overtone : BardCard
{
    /// <summary>三个关键词都带——卡面会同时显示三者的说明，边框/紫环也各自按条件亮。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat, BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    public Overtone()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        bool upbeat = IsUpbeat(cardPlay);
        bool downbeat = IsDownbeat(cardPlay);
        bool finale = IsFinale(cardPlay);

        //每个成立的关键词各多打一次；再按合奏形态把每次触发翻倍。
        //（升调/降调互斥，所以基础最多 2 个成立：「升或降」+「落幕」。）
        int triggeredCount = (upbeat ? 1 : 0) + (downbeat ? 1 : 0) + (finale ? 1 : 0);
        int extraHits = triggeredCount * MelodyTicks;

        for (int i = 0; i < extraHits; i++)
        {
            await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        await BroadcastMelody(choiceContext, BardKeywords.Upbeat, upbeat);
        await BroadcastMelody(choiceContext, BardKeywords.Downbeat, downbeat);
        await BroadcastMelody(choiceContext, BardKeywords.Finale, finale);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
