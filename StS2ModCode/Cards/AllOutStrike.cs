using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 全力一击（All Out Strike）——2 费攻击，罕见卡。
/// 造成 16 点伤害（2026-12-02 由 18 下调）。**至少拥有 55 点生命值时**，造成的伤害翻倍（升级后变为三倍）；
/// 满足条件时手牌里的这张牌**金色高亮**（2026-12-02 作者要求）。
/// </summary>
public sealed class AllOutStrike : StS2Card
{
    private const string _multiplierKey = "Multiplier";

    /// <summary>触发翻倍的生命值门槛（2026-12-02 作者口径：不再要求满血）。</summary>
    private const decimal HpThreshold = 55m;

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(16m, ValueProp.Move),
        new DynamicVar(_multiplierKey, 2m)
    ];

    /// <summary>满足翻倍条件（生命值 ≥ 55）时手牌金色高亮；典范模型（图鉴/奖励）不高亮。</summary>
    protected override bool ShouldGlowGoldInternal
        => !IsCanonical && Owner?.Creature is { } owner && owner.CurrentHp >= HpThreshold;

    public AllOutStrike()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //翻倍由下面的**乘法钩子**统一给出 —— 写进钩子，卡面数字才会跟着生命值门槛实时变
        //（在 OnPlay 里手动乘的话牌面永远只显示基础值，2026-10-17 作者要求改卡面）。
        //这里只传基础伤害，**别**再手动乘一次（会双重计入）。
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

#if BETA
    /// <summary>beta（0.111）：伤害钩子多了第 6 参 <c>CardPlay?</c>，签名照改（本体不需要它）。</summary>
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
#else
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
#endif
    {
        if (cardSource != this) return 1m;

        //⚠️ 只放大「带力量的攻击伤害」——与复节奏（Polyrhythm）/ 鼓点同款闸：
        //   附魔「腐化」的自伤也把 cardSource 记成这张牌，但它**不是** powered attack ✗
        //   （少了这道闸，满血时腐化的 2 点自伤会被翻成 4 / 升级 6 点）。
        if (!props.IsPoweredAttack()) return 1m;

        //图鉴里渲染的是 canonical 模型，对它取 Owner 会抛 CanonicalModelException（本体 AssertMutable）。
        if (!IsMutable) return 1m;

        //生命值 ≥ 55 才翻倍（2026-12-02 作者口径）。卡面预览（cardPlay 为 null）也走这条 ⇒ 牌面数字实时变。
        if (Owner?.Creature is not { } owner) return 1m;

        return owner.CurrentHp >= HpThreshold ? DynamicVars[_multiplierKey].BaseValue : 1m;
    }

    protected override void OnUpgrade()
    {
        //升级：翻倍 → 三倍。
        DynamicVars[_multiplierKey].UpgradeValueBy(1m);
    }
}
