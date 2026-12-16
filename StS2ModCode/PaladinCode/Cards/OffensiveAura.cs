using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 进攻光环（Offensive Aura）——普通攻击：1 费，光环。
/// 光环效果：对所有敌人造成 5（7）点伤害。
/// 伤害在结算时实时计算（会吃当前力量/易伤/威严等），不再用打出时快照；
/// 打出那一次走正常出牌管线（吃活力/附魔/荆棘反伤），回合开始等触发屏蔽荆棘。
/// </summary>
public sealed class OffensiveAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        // 伤害下调 1 点（5 → 4，升级仍 +2）。
        new DamageVar(4m, ValueProp.Move)
    ];

    public OffensiveAura()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        IReadOnlyList<Creature> enemies = HittableEnemies;
        if (enemies.Count == 0) return;

        // 触发时正常结算：吃当前力量、易伤、威严、虚弱等。
        await DealAuraDamage(choiceContext, enemies, DynamicVars.Damage.BaseValue);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);
}
