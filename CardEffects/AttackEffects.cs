#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace MedievalSpire.CardEffects;

// 只对主动注册的卡牌生效。特效自行挂到战斗场景，原版节点工厂无需再添加子节点。
internal static class AttackEffects
{
    internal static AttackCommand WithCastEffect(this AttackCommand attack,
        Action<AttackCommand, List<Creature>> start, Action<AttackCommand>? impact, Creature? target = null)
    {
        attack.WithAttackerFx(() =>
        {
            if (!Bootstrap.Enabled) return null;
            try
            {
                if (target != null) start(attack, [target]);
                else if (attack.Attacker?.CombatState is { } combat)
                    start(attack, combat.HittableEnemies.Where(c => c.IsAlive).ToList());
            }
            catch (Exception e) { GD.PushWarning("[CardEffects] cast " + e.Message); }
            return null;
        });
        if (impact == null) return attack;
        return attack.BeforeDamage(() =>
        {
            Impact(attack, impact);
            return Task.CompletedTask;
        });
    }

    internal static AttackCommand WithProjectileEffect(this AttackCommand attack,
        Action<AttackCommand, List<Creature>> launch, Action<AttackCommand> impact,
        float fastSeconds, float normalSeconds, float firstWindup = 0)
    {
        // 每段由原版选敌。单体回调一次，群攻逐个回调；无可见节点时回调可能缺席。
        var targets = new List<Creature>();
        attack.WithHitVfxNode(target =>
        {
            if (Bootstrap.Enabled) targets.Add(target);
            return null;
        });
        return attack.BeforeDamage(async () =>
        {
            try
            {
                if (Bootstrap.Enabled && targets.Count > 0) launch(attack, targets);
            }
            catch (Exception e) { GD.PushWarning("[CardEffects] projectile " + e.Message); }
            finally { targets.Clear(); }

            // 从 WithWaitBeforeHit 移到选敌回调之后。不可根据本地是否播放特效跳过等待。
            float extra = firstWindup;
            firstWindup = 0;
            await Cmd.CustomScaledWait(fastSeconds + extra * .65f, normalSeconds + extra);
            Impact(attack, impact);
        });
    }

    private static void Impact(AttackCommand attack, Action<AttackCommand> impact)
    {
        if (!Bootstrap.Enabled) return;
        try { impact(attack); }
        catch (Exception e) { GD.PushWarning("[CardEffects] impact " + e.Message); }
    }
}
