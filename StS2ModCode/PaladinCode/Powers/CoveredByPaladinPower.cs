using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 「护至身后」给被保护队友贴的标记：被保护者受到的**所有伤害**转由保护者
/// （<see cref="PowerModel.Applier"/>）承担——**包括被格挡的那部分**。
///
/// 引擎没有"结算前换目标"的钩子，所以走两步：
///   1. <see cref="ModifyDamageMultiplicative"/> 对被保护者返回 **0**（他本人完全不吃伤害，
///      格挡也不掉），同时把这一次的原始伤害量记下来；
///   2. <see cref="BeforeDamageReceived"/> 里把记下的量原样对保护者再走一次伤害管线
///      （same props / dealer / cardSource——保护者自己的格挡照常参与）。
///
/// 伤害管线里 multiplicative 一定在 BeforeDamageReceived 之前跑，所以两步拿到的是同一次伤害；
/// 预览路径也会调 multiplicative，但下一次真实伤害会立刻覆盖记录值，不会错位。
/// 持续到**敌方回合结束**（`AfterSideTurnEnd(Enemy)` 自灭）——正好覆盖一轮敌方攻击；
/// 保护者死亡时立即移除（此后被保护者恢复正常的受伤结算）。
/// </summary>
public sealed class CoveredByPaladinPower : PaladinPower
{
    /// <summary>本次伤害的原始量（multiplicative 记录、BeforeDamageReceived 消费）。</summary>
    private decimal _incomingThisHit;

    /// <summary>
    /// 正在"替人承伤"的重入闸：互相护住对方时 A→B→A 会无限递归，
    /// 所以转嫁出去的那一次伤害**不再二次转嫁**（战斗逻辑单线程，静态标记足够）。
    /// </summary>
    private static bool _redirectInProgress;

    private bool _protectorDied;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>多个保护者可以同时罩同一个人（各自一个实例）。</summary>
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    /// <summary>被保护者不吃任何伤害（格挡也不掉）；先把原始量记下来，稍后转给保护者。</summary>
    /// <remarks>⚠️ 0.111 的伤害钩子多一参 CardPlay?（与 GloryPower 同款分叉）。</remarks>
#if BETA
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
#endif
    {
        if (target != Owner) return 1m;
        if (_protectorDied) return 1m;
        if (Applier is not { IsAlive: true }) return 1m;

        _incomingThisHit = amount;
        return 0m;
    }

    /// <summary>把这一步记为"保护者替其承受"：同样的伤害对保护者再走一次管线。</summary>
    public override async Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner) return;
        if (_protectorDied) return;
        if (Applier is not { IsAlive: true } protector) return;

        decimal redirected = _incomingThisHit;
        _incomingThisHit = 0m;
        if (redirected <= 0m) return;
        if (_redirectInProgress) return;

        Flash();
        _redirectInProgress = true;
        try
        {
            // 0.111 的 CreatureCmd.Damage 比 0.107 多一个 CardPlay? 参数（同 WarcryPower 的分叉）。
#if BETA
            await CreatureCmd.Damage(choiceContext, protector, redirected, props, dealer, cardSource, null);
#else
            await CreatureCmd.Damage(choiceContext, protector, redirected, props, dealer, cardSource);
#endif
        }
        finally
        {
            _redirectInProgress = false;
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Remove(this);
        }
    }

    internal async Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature, bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented) return;
        if (creature != Applier) return;

        _protectorDied = true;
        await PowerCmd.Remove(this);
    }
}
