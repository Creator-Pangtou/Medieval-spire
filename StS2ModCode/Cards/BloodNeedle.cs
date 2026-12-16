using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 血针（Blood Needle）——1 费攻击，罕见卡。
/// 造成 6 点伤害；本场战斗中每回复 1 点生命都会使本牌伤害提高 1 点。
/// 升级：**不再提高伤害倍率，改为获得「保留」**（2026-09-29 作者裁定）。
///
/// 回血计数直接由本卡累计：战斗中的卡牌（牌库/手牌/弃牌堆等）都是 hook 监听者，
/// 会收到 AfterCurrentHpChanged（delta&gt;0 = 回血），累加到本场战斗字段。
/// 计数**含溢出部分**（delta 是请求量而非实际回血量）——全模组统一口径，见下面钩子的注意 2。
/// 倍率存 Increase 变量（**恒为 1**，升级不再动它；它只负责把"每点回血加几点伤害"显示到卡面）。
/// 每次战斗用的是 mutable clone（原版 Rampage 同款机制），字段在下一场战斗自动归零。
/// 多人模式：两边客户端各自跑同一确定性模拟，字段一致，无需额外同步。
/// </summary>
public sealed class BloodNeedle : StS2Card
{
    private const string _increaseKey = "Increase";

    /// <summary>本场战斗累计回血量（仅战斗内有效，每场战斗的 mutable 实例独立）。</summary>
    private decimal _healingThisCombat;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(1m),
        new DynamicVar(_increaseKey, 1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(HealBonus),
    ];

    public BloodNeedle()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    /// <summary>
    /// 任何生物 HP 变化都会广播到此（delta&gt;0 = 回血）；只累计自己的回血量。
    ///
    /// 注意 1：AfterCurrentHpChanged 走 runState 级广播（Hook.cs:374），**牌库里的持久卡
    /// （deck 卡，CombatState == null）也会收到**——若在 deck 卡上累计，残留会跨战斗保留
    /// （下一场战斗 Clone 时带入），多人下双方残留不一致还会造成 lockstep 不同步。
    /// 因此只累计战斗实例（CombatState != null）的回血；战斗实例随战斗结束丢弃，天然归零。
    ///
    /// 注意 2（**全模组统一口径**）：Heal 广播的 delta 是**完整请求量**而不是实际回血量
    /// （CreatureCmd 里 <c>Math.Min(amount, MaxHp - CurrentHp)</c> 只喂统计 HpHealed，
    /// 广播给钩子的仍是 amount）——**溢出部分照样计入**，满血时使用回血效果也照样涨伤害。
    /// 血铠 / 注射器同样如此（2026-09-24 作者拍板统一）。
    /// ⚠️ 不要"顺手"加 <c>Math.Min(delta, 净提升)</c> 之类的封顶——那会与本条口径相悖。
    /// </summary>
    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        //deck 卡不累计（战斗实例才累计）。
        if (CombatState == null) return Task.CompletedTask;
        if (creature != Owner.Creature) return Task.CompletedTask;

        //整个 delta 计入（含溢出，见注意 2）。
        if (delta > 0m)
        {
            _healingThisCombat += delta;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 战斗开始兜底归零：BeforeCombatStart 同样广播到牌库卡（Hook.cs:311），
    /// 清除任何历史残留（旧版本已污染的存档也能自愈），保证每场战斗从 0 起算。
    /// </summary>
    public override Task BeforeCombatStart()
    {
        _healingThisCombat = 0m;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 伤害加成 = 本场战斗累计回血量 × 倍率（Increase 变量，恒为 1）。
    /// </summary>
    private static decimal HealBonus(CardModel card, Creature? target)
    {
        if (card is not BloodNeedle needle) return 0m;
        return needle._healingThisCombat * card.DynamicVars[_increaseKey].BaseValue;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.CalculatedDamage).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>
    /// 升级：**不再提高伤害倍率**，改为给「保留」（2026-09-29 作者裁定）。
    ///
    /// 「保留」是**内置关键词**，角标由引擎自己渲染，描述文本里不用写（同「染疫飞针」的常驻保留）。
    /// "升级后才获得"的关键词走 <c>AddKeyword</c>——全模组统一口径（见 BardCard 里同名说明：
    /// 设计稿括号里的关键词=升级后才获得，不是常驻）。
    /// </summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}