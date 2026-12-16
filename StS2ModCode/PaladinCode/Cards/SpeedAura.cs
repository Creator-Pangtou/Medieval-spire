using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 速度光环（Speed Aura）——罕见攻击：1 费，光环。
/// 光环效果：对随机敌人造成 4（6）点伤害，抽 1 张牌。
/// 随机目标走 `Rng.CombatTargets`，多人模式两端一致；
/// 伤害在触发时正常结算（会吃当前力量/易伤/威严等）。
/// </summary>
public sealed class SpeedAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    public SpeedAura()
        // 描述就是"对随机敌人"，所以不选目标（回合开始触发也是随机）。
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        IReadOnlyList<Creature> enemies = HittableEnemies;
        if (enemies.Count == 0) return;

        Creature? target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (target == null) return;

        // 触发时正常结算：吃当前力量、易伤、威严、虚弱等。
        await DealAuraDamage(choiceContext, [target], DynamicVars.Damage.BaseValue);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);
}
