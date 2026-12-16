using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.BardCoda.Entry;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 尾音（Final Note）——2 费攻击。
/// 对所有敌人造成 5 点伤害 2 次。落幕：获得 1（2）点力量。
///
/// 落幕看的是打出**前**的剩余能量是否恰好等于本牌实际费用，
/// 也就是"这张牌正好把你的能量花光"（见 BardCard.IsFinale 的时序说明）。
/// </summary>
public sealed class FinalNote : BardCard
{
    /// <summary>攻击段数（固定 2 段，不随升级变化）。</summary>
    private const int HitCount = 2;

    /// <summary>落幕。描述里手写金色关键词（游戏不会自动追加）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Finale];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new PowerVar<StrengthPower>(1m)
    ];

    public FinalNote()
        : base(2, CardType.Attack, CardRarity.Basic, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).WithHitCount(HitCount).TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithCastEffect(Fx.Play, Fx.Hit)
            .Execute(choiceContext);

        //落幕：这张牌正好花光能量 → 获得力量（合奏形态下触发多次）。
        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：落幕 = 获得力量。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;

        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature,
            DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["StrengthPower"].UpgradeValueBy(1m);
    }
}
