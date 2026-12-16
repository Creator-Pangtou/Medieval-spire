using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 舍命（Reckless Strike）——普通攻击：0 费。
/// 失去 3（2）点生命值，造成 10（13）点伤害。
///
/// 掉血走 <see cref="DamageProps.cardHpLoss"/>（不可格挡、不吃增伤），与「奉献」「血盾」
/// 同口径，会正常触发十字吊坠 / 忍受苦痛这类"失去生命值"钩子。
/// 升级是**少掉 1 点血**（3 → 2），伤害 +3（10 → 13）。
/// </summary>
public sealed class RecklessStrike : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(3m),
        new DamageVar(10m, ValueProp.Move)
    ];

    public RecklessStrike()
        : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        // 先失去生命，再造成伤害（按设计稿顺序）。
        await CreatureCmd.Damage(
            choiceContext, Owner.Creature, DynamicVars.HpLoss.BaseValue,
            DamageProps.cardHpLoss, Owner.Creature);

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.HpLoss.UpgradeValueBy(-1m);
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
