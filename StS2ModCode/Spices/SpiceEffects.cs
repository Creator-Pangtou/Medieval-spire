using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer; // ThrowingPlayerChoiceContext
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Compat;
using StS2Mod.StS2ModCode.Utils;
using MegaCrit.Sts2.Core.ValueProps; // ValueProp

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>目标范围：自身 / 随机敌人（种子随机，CombatTargets 桶）/ 所有敌人 / 全场（含自己与队友）。</summary>
public enum SpiceEffectTarget
{
    Self,
    RandomEnemy,
    AllEnemies,
    AllCreatures,
}

/// <summary>形态一：开战即时施加某 power 若干层。</summary>
public sealed record InstantPowerEffect(SpiceEffectTarget Target, ModelId PowerId, decimal Stacks);

/// <summary>形态一（非 power）：开战即时获得格挡（海洋藻）。</summary>
public sealed record InstantGainBlockEffect(decimal Amount);

/// <summary>第 N 回合触发的效果类别。</summary>
public enum TurnEffectKind
{
    /// <summary>给 目标 施加 power（目标为 Self 时给自己）。</summary>
    Power,

    /// <summary>自己回复生命（Amount）。</summary>
    HealSelf,

    /// <summary>对所有敌人造成伤害（Amount，无力量加成）。</summary>
    DamageAll,

    /// <summary>击晕所有敌人（无下一行动 id，回合同强制晕）。</summary>
    StunAll,

    /// <summary>汲取：随机敌人 减 力/敏（Amount），自己 增 力/敏（Amount）——乐加之爪。</summary>
    DrainStrengthDexterity,
}

/// <summary>形态二：第 N 回合（自己回合序）开始时触发一次。</summary>
public sealed record TurnEffect(int TurnNumber, TurnEffectKind Kind, SpiceEffectTarget Target, ModelId? PowerId, decimal Amount);

/// <summary>形态三：战斗胜利后效果（当前=金币）。</summary>
public sealed record PostCombatEffect(decimal Gold);

// ============ 第二批药材新增（2026-12-03） ============

/// <summary>开战即时伤害（随机敌人；无力量加成、无视格挡）。</summary>
public sealed record InstantDamageEffect(SpiceEffectTarget Target, decimal Amount);

/// <summary>开战即时永久提高最大生命（同时回复等量，先例 TissueCollectionPower）。</summary>
public sealed record InstantGainMaxHpEffect(decimal Amount);

/// <summary>每回合开始重复触发的效果类别。</summary>
public enum RecurringTurnKind
{
    /// <summary>给自己施加某 power（硬化外壳等）。</summary>
    PowerSelf,

    /// <summary>每有一个攻击意图的敌人获得 Amount 点格挡（花园鳍）。</summary>
    BlockPerAttackingEnemy,
}

/// <summary>自己每回合开始时重复触发（每场战斗每次自己回合都触发）。</summary>
public sealed record RecurringTurnEffect(RecurringTurnKind Kind, ModelId? PowerId, decimal Amount);

/// <summary>每打出一张技能牌触发（感染四面体）。</summary>
public sealed record SkillPlayedEffect(SpiceEffectTarget Target, ModelId PowerId, decimal Stacks);

/// <summary>每抽到一张状态牌触发（蜂巢）。</summary>
public sealed record StatusDrawEffect(decimal Block, bool AddEthereal);

/// <summary>每场战斗第一回合触发（史莱姆粘液）。</summary>
public sealed record FirstTurnEffect(decimal Energy, int SlimedCards);

/// <summary>满足条件的敌人死亡时回血（寄生虫）。</summary>
public sealed record EnemyDeathEffect(decimal Heal);

/// <summary>战斗结束后把自身变化为另一药材（闪光果 → 闪光果核）。</summary>
public sealed record TransformAfterCombatEffect(ModelId Next, int Combats);

/// <summary>
/// 香料效果执行器：三形态的"目标枚举 + 命令分发"唯一实现。
/// 纪律：随机一律 runState.Rng.CombatTargets（官方"战斗内随机目标"桶），禁 new Random；
/// 全部命令为确定性 Command，各端同逻辑点执行即一致。
/// </summary>
public static class SpiceEffectRunner
{
    /// <summary>开战即时：施加 power 或获得格挡。</summary>
    public static Task RunInstantAsync(Player owner, InstantPowerEffect effect)
    {
        if (owner.Creature.CombatState is not { } combat)
            return Task.CompletedTask;
        return ApplyPowerToTargetsAsync(owner, combat, effect.Target, effect.PowerId, effect.Stacks);
    }

    /// <summary>开战即时（格挡形态）。</summary>
    public static Task RunInstantBlockAsync(Player owner, InstantGainBlockEffect effect) =>
        //Unpowered = 香料（遗物类效果）给的格挡：不吃敏捷加成，也不被脆弱削减。
        CreatureCmd.GainBlock(owner.Creature, effect.Amount, ValueProp.Unpowered, null);

    /// <summary>开战即时伤害（随机敌人；无力量加成、无视格挡，与火箭钳同口径）。</summary>
    public static Task RunInstantDamageAsync(Player owner, InstantDamageEffect effect)
    {
        if (owner.Creature.CombatState is not { } combat)
            return Task.CompletedTask;
        List<Creature> alive = combat.Enemies.Where(e => e.IsAlive).ToList();
        if (alive.Count == 0)
            return Task.CompletedTask;
        Creature pick = alive[combat.RunState.Rng.CombatTargets.NextInt(alive.Count)];
        return EngineCompat.DamageAsync(new ThrowingPlayerChoiceContext(), new[] { pick },
            effect.Amount, ValueProp.Unpowered | ValueProp.Unblockable, owner.Creature, null, null);
    }

    /// <summary>开战即时永久提高最大生命并回复等量。</summary>
    public static Task RunInstantMaxHpAsync(Player owner, InstantGainMaxHpEffect effect) =>
        CreatureCmd.GainMaxHp(owner.Creature, effect.Amount);

    /// <summary>按目标枚举施加 power（每回合叠层 / 每技能牌给随机敌人等复用）。</summary>
    public static Task RunPowerAsync(Player owner, SpiceEffectTarget target, ModelId powerId, decimal stacks)
    {
        if (owner.Creature.CombatState is not { } combat)
            return Task.CompletedTask;
        return ApplyPowerToTargetsAsync(owner, combat, target, powerId, stacks);
    }

    /// <summary>回合触发分发。</summary>
    public static Task RunTurnAsync(Player owner, TurnEffect effect)
    {
        if (owner.Creature.CombatState is not { } combat)
            return Task.CompletedTask;

        switch (effect.Kind)
        {
            case TurnEffectKind.Power:
                return effect.PowerId is { } pid
                    ? ApplyPowerToTargetsAsync(owner, combat, effect.Target, pid, effect.Amount)
                    : Task.CompletedTask;

            case TurnEffectKind.HealSelf:
                return CreatureCmd.Heal(owner.Creature, effect.Amount);

            case TurnEffectKind.DamageAll:
                List<Creature> enemies = combat.Enemies.Where(e => e.IsAlive).ToList();
                if (enemies.Count == 0)
                    return Task.CompletedTask;
                return EngineCompat.DamageAsync(new ThrowingPlayerChoiceContext(), enemies, effect.Amount,
                    ValueProp.Unpowered | ValueProp.Unblockable, owner.Creature, null, null);

            case TurnEffectKind.StunAll:
                return StunAllAsync(owner, combat);

            case TurnEffectKind.DrainStrengthDexterity:
                return DrainAsync(owner, combat, effect.Amount);

            default:
                return Task.CompletedTask;
        }
    }

    /// <summary>战后：金币（最终 Boss 无奖励屏也直接生效）。</summary>
    public static Task RunPostAsync(Player owner, PostCombatEffect effect) =>
        effect.Gold > 0 ? PlayerCmd.GainGold(effect.Gold, owner) : Task.CompletedTask;

    // ---- 内部 ----

    /// <summary>
    /// 动态 power 施加（复刻泛型 Apply 的实例策略：先查已存在实例→改量，否则 canonical.ToMutable 再施加）。
    /// 注意：非泛型 PowerCmd.Apply 要求传入的是【可变实例】（内部 AssertMutable），绝不能直接传 canonical。
    /// </summary>
    private static async Task ApplyPowerToTargetsAsync(Player owner, MegaCrit.Sts2.Core.Combat.ICombatState combat,
        SpiceEffectTarget target, ModelId powerId, decimal stacks)
    {
        PowerModel? canonical = ModelDb.GetByIdOrNull<PowerModel>(powerId);
        if (canonical == null || stacks == 0m)
            return;
        var ctx = new ThrowingPlayerChoiceContext();
        Creature? applier = owner.Creature;

        if (target == SpiceEffectTarget.Self)
        {
            await ApplyDynamicAsync(ctx, canonical, owner.Creature, stacks, applier);
            return;
        }

        if (target == SpiceEffectTarget.RandomEnemy)
        {
            List<Creature> alive = combat.Enemies.Where(e => e.IsAlive).ToList();
            if (alive.Count == 0)
                return;
            Creature pick = alive[combat.RunState.Rng.CombatTargets.NextInt(alive.Count)];
            await ApplyDynamicAsync(ctx, canonical, pick, stacks, applier);
            return;
        }

        IEnumerable<Creature> targets = target == SpiceEffectTarget.AllCreatures
            ? combat.Creatures.Where(e => e.IsAlive)
            : combat.Enemies.Where(e => e.IsAlive);

        foreach (Creature t in targets.ToList())
            await ApplyDynamicAsync(ctx, canonical, t, stacks, applier);
    }

    private static async Task ApplyDynamicAsync(PlayerChoiceContext ctx, PowerModel canonical, Creature target,
        decimal stacks, Creature? applier)
    {
        PowerModel? existing = PowerCmd.FindExistingInstanceForStacking(canonical, target, applier);
        if (existing != null)
        {
            await PowerCmd.ModifyAmount(ctx, existing, stacks, applier, null);
            return;
        }
        PowerModel instance = canonical.ToMutable();
        await PowerCmd.Apply(ctx, instance, target, stacks, applier, null);
    }

    private static async Task StunAllAsync(Player owner, MegaCrit.Sts2.Core.Combat.ICombatState combat)
    {
        foreach (Creature enemy in combat.Enemies.Where(e => e.IsAlive).ToList())
            await MonsterStun.StunAsync(enemy);
    }

    private static async Task DrainAsync(Player owner, MegaCrit.Sts2.Core.Combat.ICombatState combat, decimal amount)
    {
        // 吸取：随机敌人**永久** -力/-敏（负数直接压在 Strength/Dexterity 上，AllowNegative 不会移除），自己 +力/+敏。
        // （旧实现给敌人挂 Stall 的"临时减力/减敏"包装，敌人身上看不到实际扣减；2026-12-03 作者报。）
        List<Creature> alive = combat.Enemies.Where(e => e.IsAlive).ToList();
        if (alive.Count == 0)
            return;
        Creature target = alive[combat.RunState.Rng.CombatTargets.NextInt(alive.Count)];

        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>(ctx, target, -amount, owner.Creature, null);
        await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.DexterityPower>(ctx, target, -amount, owner.Creature, null);
        await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>(ctx, owner.Creature, amount, owner.Creature, null);
        await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.DexterityPower>(ctx, owner.Creature, amount, owner.Creature, null);
    }
}
