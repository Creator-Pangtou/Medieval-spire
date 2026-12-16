using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神盾（Divine Shield）——多人专属罕见攻击：1 费。
/// 造成 8（10）点伤害；**这张牌在本场战斗中每次被打出都永久 +1 段**，然后交给一名随机盟友。
///
/// 段数记在战斗克隆的 `_extraHits` 上（换牌堆不丢），卡面 `{Hits}` 实时显示——每打出一次
/// 就 +1，盟友拿到的是"下一手会打几段"的数字（照原版魔球 TheBall 的卡面口径）。
///
/// 交给盟友**照抄原版魔球 TheBall**：
///   · 0.111（BETA）：覆写 `GetResultLocationForCardPlay()` 改写这张牌的落点——
///     玩家 = 随机盟友，若落点是弃牌堆则改成抽牌堆随机位。**同一张牌**由引擎的正常
///     结算后移动搬走，视觉/动画/牌堆事件全走原版管线；
///   · 0.107：没有"改写落点玩家"的接口 → 回退为手动复制一份给盟友（继承段数）放进其
///     **抽牌堆随机位**，本张用 `RemoveFromCombat(this)`（**不带 skipVisuals**）离场。
/// ⚠️ 旧实现用 `RemoveFromCombat(this, skipVisuals: true)` 手动移除，跳过视觉清理 →
/// 打出的牌会一直悬浮在屏幕中间（2026-11-11 玩家报告）；现在不再走那条路。
/// 多段攻击每段都吃力量（`WithHitCount` + 普通攻击管线）。
/// </summary>
public sealed class DivineShield : PaladinCard
{
    private int _extraHits;

    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint =>
        CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("Hits", 1m)
    ];

    public DivineShield()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    /// <summary>给交给盟友的副本继承段数（同时刷新卡面 {Hits}）。</summary>
    private void InheritExtraHits(int extraHits)
    {
        _extraHits = extraHits;
        DynamicVars["Hits"].BaseValue = 1 + _extraHits;
    }

    /// <summary>
    /// 0.111：照抄魔球 TheBall——把这张牌的结算落点改成随机盟友；
    /// 本来要进弃牌堆的则改进抽牌堆随机位置（不占盟友手牌、也不在打出的同一回合里被立刻摸到）。
    /// </summary>
#if BETA
    protected override CardLocation GetResultLocationForCardPlay()
    {
        CardLocation location = base.GetResultLocationForCardPlay();
        if (CombatState is not { } combatState) return location;

        List<Creature> allies = combatState.GetTeammatesOf(Owner.Creature)
            .Where(c => c is { IsAlive: true, IsPlayer: true } && c.Player != Owner)
            .ToList();
        if (allies.Count == 0) return location;

        if (Owner.RunState.Rng.CombatTargets.NextItem(allies)?.Player is { } allyPlayer)
        {
            location.player = allyPlayer;
        }
        if (location.pileType == PileType.Discard)
        {
            location.pileType = PileType.Draw;
            location.position = CardPilePosition.Random;
        }
        return location;
    }
#endif

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        int hits = 1 + _extraHits;
        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .WithWaitBeforeHit(0.1f, 0.15f)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        // 本场战斗永久 +1 段；卡面显示的是"下一次打出"的段数。
        InheritExtraHits(_extraHits + 1);

#if !BETA
        // 0.107 没有 GetResultLocationForCardPlay（不能改落点玩家）：
        // 手动复制一份给随机盟友的抽牌堆（继承段数），本张再正常离场（带视觉清理）。
        if (Owner.Creature.CombatState is not { } combatState) return;

        List<Creature> allies = combatState.PlayerCreatures
            .Where(c => c.IsAlive && c.IsPlayer && c != Owner.Creature && c.Player != null)
            .ToList();
        if (allies.Count == 0) return;

        Creature? ally = Owner.RunState.Rng.CombatTargets.NextItem(allies);
        if (ally?.Player is not { } allyPlayer) return;

        CardModel copy = combatState.CreateCard(ModelDb.Card<DivineShield>(), allyPlayer);
        if (copy is DivineShield copyShield)
        {
            copyShield.InheritExtraHits(_extraHits);
        }

        await CardPileCmd.AddGeneratedCardToCombat(
            copy, PileType.Draw, Owner, CardPilePosition.Random);
        await CardPileCmd.RemoveFromCombat(this);
#endif
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);
}
