using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 擒王（King Slayer）——罕见攻击：1 费，造成 8（10）点伤害。
/// 对精英造成 2 倍伤害，对 Boss 造成 3 倍伤害。
///
/// 倍率写在 `ModifyDamageMultiplicative` 里而不是 OnPlay 里手改伤害：
///   · 引擎在**预览路径**也会带目标调用这个钩子（`DamageVar.UpdateCardPreview`
///     → `Hook.ModifyDamage(..., target, ...)`），所以把牌移到精英/Boss 身上时
///     卡面会直接显示翻倍后的数值；
///   · 乘法钩子在加法（力量等）之后结算，所以是"整体乘倍数"。
///
/// 敌人类型取 <c>CombatState.Encounter.RoomType</c>（这场战斗的敌人构成），
/// **不是**当前房间类型：事件房/特殊遭遇里的精英战斗同样吃倍数。
/// 另外只认**主敌人**（<c>Creature.IsPrimaryEnemy</c>）：爪牙/幻影这类
/// `MinionPower`/`IllusionPower` 的次级敌人不吃倍数（例如女王战的火炬头）。
/// </summary>
public sealed class KingSlayer : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    public KingSlayer()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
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
        if (IsCanonical) return 1m;
        if (Owner is not { } owner) return 1m;
        if (target == null || target.Side == owner.Creature.Side) return 1m;

        // 爪牙/幻影（MinionPower/IllusionPower）是次级敌人，不吃精英/Boss 倍数。
        if (!target.IsPrimaryEnemy) return 1m;

        // 按敌人类型（本场遭遇的构成）判定，不看当前房间类型。
        return CombatState?.Encounter?.RoomType switch
        {
            RoomType.Elite => 2m,
            RoomType.Boss => 3m,
            _ => 1m
        };
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
