using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 破阵（Breakthrough）——普通攻击：1 费。
/// 造成 4（6）点伤害，获得 4（6）点格挡；**荣耀对这张牌的加成翻倍**。
///
/// 荣耀的常规加成由 <see cref="GloryPower"/> 提供（正荣耀→卡牌格挡、负荣耀→攻击伤害）；
/// 这张牌让同一份加成翻倍：
///   · <see cref="GloryPower"/> 里对 <c>cardSource is PaladinBreakthrough</c> 直接跳过它的常规倍率；
///   · 本卡自己的 `ModifyBlockMultiplicative` / `ModifyDamageMultiplicative` 返回
///     `1 + 2×|荣耀|/10`，所以最终正好是「每层 +20%」。
/// 这样卡面预览（走同一套 Hook.ModifyBlock/ModifyDamage）也会显示翻倍后的数值。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.111/0.113/0.114 本体都有 Models.Cards.Breakthrough）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-BREAKTHROUGH
// （卡图路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-BREAKTHROUGH")]
public sealed class PaladinBreakthrough : PaladinCard
{
    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new BlockVar(4m, ValueProp.Move)
    ];

    public PaladinBreakthrough()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    /// <summary>正荣耀：这张牌获得的格挡按「每层 +20%」结算（荣耀本体已跳过）。</summary>
    public override decimal ModifyBlockMultiplicative(
        Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != this) return 1m;
        if (Owner is not { } owner || target != owner.Creature) return 1m;

        int glory = owner.Creature.GetPower<GloryPower>()?.Amount ?? 0;
        return glory > 0 ? 1m + glory * 2m / 10m : 1m;
    }

#if BETA
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
#endif
    {
        if (cardSource != this) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        if (Owner is not { } owner) return 1m;

        int glory = owner.Creature.GetPower<GloryPower>()?.Amount ?? 0;
        return glory < 0 ? 1m + -glory * 2m / 10m : 1m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
