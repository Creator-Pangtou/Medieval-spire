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
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 锋利光环（Sharp Aura）——1 费普通攻击，光环。
/// 光环效果：对随机敌人造成 7（10）点伤害，并给予 1 层易伤。
///
/// 打出那一次沿用玩家选的目标、走正常出牌管线（吃活力/附魔/荆棘反伤）；
/// 回合开始等光环触发才用 <c>Rng.CombatTargets</c> 随机选敌，并照文档屏蔽荆棘。
/// </summary>
public sealed class SharpAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        // 伤害下调 2 点（7 → 5，升级仍 +3）。
        new DamageVar(5m, ValueProp.Move),
        new PowerVar<VulnerablePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public SharpAura()
        // 打出那一次沿用玩家选的目标（正常出牌），回合开始触发仍然随机。
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        Creature? target = PickSingleTarget();
        if (target == null) return;

        await DealAuraDamage(choiceContext, [target], DynamicVars.Damage.BaseValue);

        if (target.IsAlive)
        {
            //光环的回合开始触发不是"打出"：cardSource 传 null，别让不安油灯挂起一张永远不会
            //再 AfterCardPlayed 的牌（见 MagicStone 守藏同款注释）。
            await PowerCmd.Apply<VulnerablePower>(
                choiceContext, target, DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, null);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);
}
