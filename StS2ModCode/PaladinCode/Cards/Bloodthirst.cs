using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 嗜血（Bloodthirst）——稀有攻击：1 费。
/// 造成 3（4）点伤害 3 次；斩杀时（这一击打死了目标）回复 3（4）点生命值。
///
/// 击杀判据照本体 Feed / HandOfGreed / TheHunt 的原版口径，两件事缺一不可：
///   · 出牌时目标的每个 power 都允许触发 Fatal
///     （`ShouldOwnerDeathTriggerFatal()`——千足虫分段的 power 在其他段还活着时返回 false，
///      所以打死任意一段不算斩杀；MinionPower 同理）；
///   · `DamageResult.WasTargetKilled`（`AttackCommand.Results` 里任一结果为击杀即算；
///     只有一段能击杀，所以最多回一次）。
/// ⚠️ 必须**在攻击前**取 powers：目标死后 power 会被移除，事后就查不到了。
/// </summary>
public sealed class Bloodthirst : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Fatal)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new HealVar(3m)
    ];

    public Bloodthirst()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        // 原版「斩杀」口径：出牌时目标身上所有 power 都允许触发 Fatal 才算数
        // （千足虫分段：还有别的段活着时 ShouldOwnerDeathTriggerFatal()=false）。
        // 必须在攻击前取，目标死后 power 就被移除了。
        bool shouldTriggerFatal = target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        AttackCommand command = await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitCount(3)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .WithWaitBeforeHit(0.1f, 0.15f)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        bool killed = shouldTriggerFatal && command.Results
            .SelectMany(results => results)
            .Any(result => result.WasTargetKilled);
        if (killed)
        {
            await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Heal.UpgradeValueBy(1m);
    }
}
