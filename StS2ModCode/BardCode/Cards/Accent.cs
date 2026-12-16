using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.BardCoda.Entry;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 重音（Accent）——2 费攻击（普通）。
/// 造成 7（10）点伤害并给予 1 层易伤。升调获得 1 点能量，升级后额外给予 1 层易伤。
/// </summary>
public sealed class Accent : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Upbeat];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new PowerVar<VulnerablePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public Accent()
        : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithCastEffect(Fx.Play, Fx.Hit, target)
            .Execute(choiceContext);

        await PowerCmd.Apply<VulnerablePower>(choiceContext, target,
            DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);

        await TriggerUpbeat(choiceContext, cardPlay, _ => ApplyUpbeat(choiceContext, target, true));
    }

    public override Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
        => keyword == BardKeywords.Upbeat
            ? ApplyUpbeat(choiceContext, play?.Target, false)
            : Task.CompletedTask;

    private async Task ApplyUpbeat(PlayerChoiceContext choiceContext, Creature? target, bool played)
    {
        // 滑弦强制触发时没有实际出牌，不能向不安油灯传入本牌作为来源。
        if (IsUpgraded && target != null)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target,
                DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, played ? this : null);
        }
        await PlayerCmd.GainEnergy(1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}
