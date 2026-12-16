using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 音符打击（Note Strike）——1 费攻击（普通）。
/// 造成 9（13）点伤害。获得 2（3）层韵律。
///
/// 它是攻击牌（GainsBlock 为 false），所以**不会消耗已有的韵律**——
/// 先打音符打击攒韵律、再打击/防御/和弦把它花掉，是这张牌的正常用法。
/// </summary>
public sealed class NoteStrike : BardCard
{
    /// <summary>「打击」标签 —— 吃到「打击木桩」那类「带打击标签的牌」的加成
    /// （本体**所有**名字带 Strike 的牌都挂了它；2026-10-15 作者报我们这几张漏了）。</summary>
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new PowerVar<CadencePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public NoteStrike()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await PowerCmd.Apply<CadencePower>(choiceContext, Owner.Creature,
            DynamicVars["CadencePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["CadencePower"].UpgradeValueBy(1m);
    }
}
