using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 充能法球（Charging Orb，原「寻敌法球」Homing Orb）——普通攻击：1 费，造成 10 点伤害。
/// **不是法术**（2026-12-05 作者口径：不再带「法术」词条）。
/// **守藏**：
///   · 基础版：在本场战斗中升级这张牌（进入"充能"形态）；
///   · 升级版（充能）：对随机敌人造成 12 + 力量 点伤害，然后降级这张牌（仅本场战斗）。
///
/// ⚠️ entry 仍为 `STS2MOD-HOMING_ORB`（类名/卡图/本地化键都不动）——只改显示名，
/// 保证已发布版本里的存档卡牌引用不失效。
///
/// 守藏伤害的口径（设计稿注释）：
///   · **吃力量加成**（手动把拥有者当前力量加进伤害）；不再吃智慧（非法术）；
///   · **不算攻击伤害** —— 用 `ValueProp.Unpowered`，所以不触发荆棘 / 人体蜂巢，
///     也不计入任何"攻击伤害"计数（本体里力量与这些触发都以 `IsPoweredAttack` 为门槛，
///     两者不可能同时成立，这里按设计稿取"吃力量、不触发"的组合，手动补力量）。
/// </summary>
public sealed class HomingOrb : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new CalculationExtraVar(1m),
        new DynamicVar("HoardBase", 12m),
        // 变量名沿用 WisdomScaledVar（本质是"指定基础键 + 1×倍率"的通用现算）。
        // 这里倍率 = 力量：卡面与实际伤害同一公式（12 + 力量）。
        new WisdomScaledVar("CalculatedHoardDamage", "HoardBase").WithMultiplier(StrengthMultiplier)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public HomingOrb()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>升级只切换守藏形态（基础 → 充能），不改伤害。</summary>
    protected override void OnUpgrade()
    {
    }

    /// <summary>
    /// 守藏：基础版升级本牌；充能版（升级后）对随机敌人打一发"吃力量但不算攻击伤害"的
    /// 12 + 力量 伤害，然后降级回基础牌。升级/降级都只作用于本场战斗的卡牌实例。
    /// </summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;

        // 基础版：在本场战斗中升级这张牌，下一轮守藏变成"充能"形态。
        if (!IsUpgraded)
        {
            CardCmd.Upgrade(this);
            return;
        }

        // 充能版：先打伤害，再降级。
        if (CombatState is { } state)
        {
            Creature? target = owner.RunState.Rng.CombatTargets.NextItem(state.HittableEnemies);
            if (target is not null)
            {
                // 力量已经算在 CalculatedHoardDamage 里（与卡面预览同一公式），这里不能再加。
                decimal damage = ((CalculatedVar)DynamicVars["CalculatedHoardDamage"]).Calculate(null);

                await CreatureCmd.Damage(
                    choiceContext, target, damage, ValueProp.Unpowered, owner.Creature, cardSource: this, cardPlay: null);
            }
        }

        CardCmd.Downgrade(this);
    }

    /// <summary>
    /// 卡面数值 = 12（HoardBase）+ 1 × 力量。
    /// 力量必须进预览：实际伤害是"吃力量、但 Unpowered 不算攻击伤害"，若只在结算时手动加，
    /// 卡面会写死（玩家看不到力量加成）——2026-12-05 作者提醒。
    /// </summary>
    private static decimal StrengthMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : (card.Owner?.Creature?.GetPower<StrengthPower>()?.Amount ?? 0m);
}
