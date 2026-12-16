using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 还击（Riposte）——罕见攻击：3 费，造成 6(9) 点伤害。
///
///   · **每当你完全抵挡敌人的攻击时**，无论这张牌在哪个战斗牌堆，自动打出它（不耗能量）；
///   · **每当你失去生命值时**，这张牌在本场战斗中伤害 -1（可重复，最低 0）。
///
/// ## 完全抵挡
/// 判据与起始遗物「十字吊坠」完全一致：`DamageResult.UnblockedDamage == 0` +
/// 敌人打出的攻击（`props.IsPoweredAttack()` 且 dealer 在对面）；被韧性减免到 0 也算，
/// 多段攻击每段分别判定一次。
///
/// ## 自动打出
/// 卡牌本身是战斗钩子监听者（所有战斗牌堆里的牌都会被遍历），所以覆写
/// <c>AfterDamageReceived</c> 即可。触发时把这张牌移到结算堆再走
/// <c>CardCmd.AutoPlay</c>（不扣能量、照常走 BeforeCardPlayed → OnPlay → AfterCardPlayed）；
/// 目标由引擎从 `Rng.CombatTargets` 随机挑，多人同步。
/// 如果这张牌已经在结算堆（正在打出）或还在本体牌组，跳过，避免自己触发自己。
///
/// ## 伤害成长
/// 判据照十字吊坠的"失去生命值"：<c>AfterCurrentHpChanged</c> 且 delta &lt; 0，
/// 每次掉血事件算一次（不按掉血量），本场战斗中这张牌**伤害 +1**（2026-11-09 由 -1 改来）。
/// 成长写在**本实例的 DynamicVar**（`Damage.BaseValue`），所以：
///   · 卡面数字会跟着变（预览走同一条 BaseValue）；
///   · 每张同名卡各自记账（设计稿说的是"这张牌"）；
///   · 只记**战斗克隆**（`PileType.Deck` 本体跳过），每场战斗克隆重建后自动复位。
///
/// ⚠️ `AfterCurrentHpChanged` 是 run 级广播：战斗期间 `RunState.IterateHookListeners`
/// 会同时遍历**牌组本体**（`player.Deck.Cards`）和战斗牌堆里的克隆。不挡牌组本体的话，
/// 惩罚会写进牌组卡、跟着存档跨战斗保留（2026-11-09 踩过）。
///
/// ⚠️ 不要在 `OnPlay` 里临时加减伤害：那样卡面不会更新（见项目记忆
/// `sts2mod-card-value-display`）。
/// </summary>
public sealed class Riposte : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        // 基础 4（升级 6）。
        new DamageVar(4m, ValueProp.Move)
    ];

    public Riposte()
        : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        // 手动打出：沿用角色的命中帧（0.625s，锤子落点）。
        // 被多段攻击逐段触发的自动还击（IsAutoPlay）：按 0.15s 快出伤——
        // 否则敌人一次 5~6 段攻击会排 5~6 次完整挥击等待，战斗像卡住（2026-12-08 作者反馈）。
        float animDelay = cardPlay.IsAutoPlay ? 0.15f : Owner.Character.AttackAnimDelay;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithAttackerAnim("Attack", animDelay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>完全抵挡敌人的一次攻击 → 自动打出（多段攻击每段各判一次）。</summary>
    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        try
        {
            if (Owner is not { } owner || target != owner.Creature) return;
            if (!props.IsPoweredAttack()) return;
            if (dealer == null || dealer.Side == owner.Creature.Side) return;
            if (result.UnblockedDamage > 0) return;

            await AutoPlayFromFullBlockAsync(choiceContext);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] Riposte full-block handler failed: {e.Message}");
        }
    }

    /// <summary>失去生命值 → 本场战斗伤害 -1（每次掉血事件算一次，最低 0）。</summary>
    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        try
        {
            if (Owner is not { } owner || creature != owner.Creature) return Task.CompletedTask;
            if (delta >= 0) return Task.CompletedTask;

            // 只记战斗克隆：run 级广播也会送到牌组本体（PileType.Deck），
            // 记在它身上会跟着牌组跨战斗保留。克隆每场战斗重新生成，天然复位。
            if (Pile is not { } pile || pile.Type == PileType.Deck) return Task.CompletedTask;

            DynamicVars.Damage.BaseValue += 1m;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] Riposte hp-loss handler failed: {e.Message}");
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 完全抵挡：无论在哪里都自动打出（正在结算中/本体牌组则跳过）。
    ///
    /// **保留完整出牌动画**（作者 2026-12-08 明确要求：动画不要去掉）。
    /// 多段攻击逐段触发时，每段排一次完整出牌动画（入结算堆 `0.35s` + 飞牌 + 收尾）；
    /// 加速只做在 `OnPlay` 的挥击等待上（自动还击 0.625 → 0.15s，见 OnPlay 注释）。
    /// 若以后仍嫌慢，可选的更进一步：给这两处补 `skipVisuals`（会看不到卡牌飞出），
    /// 或把「每段判定」改成「每次攻击判定一次」（属于数值改动）。
    /// </summary>
    private async Task AutoPlayFromFullBlockAsync(PlayerChoiceContext choiceContext)
    {
        if (Pile is { } pile && (pile.Type == PileType.Play || pile.Type == PileType.Deck)) return;

        if (Pile != null)
        {
            await CardPileCmd.Add(this, PileType.Play);
        }

        await CardCmd.AutoPlay(choiceContext, this, null);
    }

    protected override void OnUpgrade()
    {
        // 4 → 6。
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
