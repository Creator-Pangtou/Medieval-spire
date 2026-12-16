using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.PaladinRadiance.Entry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 至圣斩（Holy Smite）——稀有攻击，X 费。
/// 造成 8（11）倍 X 点伤害；你每在一回合内打出两张**非至圣斩**的攻击牌，
/// 无论何处打出这张牌（自动打出、不扣能量）。
///
/// X 费写法照本体「穿刺」/本模组「不动如山」：`HasEnergyCostX => true`、构造传 0 费；
/// X 取 `ResolveEnergyXValue()`。自动打出时由 `CardCmd.AutoPlay` 捕获**当前能量**作为 X
/// （统一行为，见 AutoPlay 的 skipXCapture 说明），所以自动打出也能打出正常伤害。
///
/// 触发口径：每张副本各自记账（`_attacksThisTurn`），自己回合开始清零；
/// 计入所有「非至圣斩的攻击牌」（含自动打出的），多张至圣斩会在同一时刻各自触发。
/// 自动打出沿用「还击」的写法：先把牌移到结算堆再 `CardCmd.AutoPlay`；
/// 正在结算中（Play）或还在本体牌组（Deck）的副本跳过。
/// </summary>
public sealed class HolySmite : PaladinCard
{
    private int _attacksThisTurn;

    protected override bool HasEnergyCostX => true;

    /// <summary>
    /// 「倍率」口径说明（2026-11-18 作者要求）：力量等伤害加成作用于**基础伤害**，
    /// 不是最终伤害。文案在本模组的 <c>vow_ui</c> 表（HOLY_SMITE_MULTIPLIER.*）。
    /// </summary>
    private static IHoverTip MultiplierTip => new HoverTip(
        new LocString("vow_ui", "HOLY_SMITE_MULTIPLIER.title"),
        new LocString("vow_ui", "HOLY_SMITE_MULTIPLIER.description"));

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [MultiplierTip];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    public HolySmite()
        : base(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        int x = ResolveEnergyXValue();
        if (x <= 0) return;

        // ⚠️ 口径（2026-11-13 作者拍板）：力量/附魔等**伤害加成作用于「每点 X」的倍率**，
        // 然后整体乘 X，**仍然只结算一段**。不能写成 `Attack(BaseValue * x)`——那样加成
        // 只会加一次在总值上（8×3+2=26），与卡面 `{Damage:diff()}`（8+2=10，暗示 10×3=30）
        // 对不上；也不能写成 `WithHitCount(x)`——那是 X 段，会多触发荆棘/受击等。
        //
        // 做法：先按引擎的完整伤害管线算出「每点 X 的最终值」，再反推出一个单段原始值 raw，
        // 使引擎对 raw 再跑一遍管线后正好得到「每点 X 最终值 × X」。
        // 管线形如 f(d) = ((d + eAdd) * eMult + pAdd) * pMult（附魔加法/倍率 → 力量等加法 → 易伤等倍率），
        // 令 f(raw) = f(B) * x，可解出：
        //   raw = ((B + eAdd) * eMult + pAdd) * x / eMult - eAdd - pAdd / eMult
        // 其中 eAdd/eMult 取附魔自己的两个方法，pAdd 用 Additive-only 钩子反推。
        // Cap（无实体等）不参与预计算——它应在最终那一段上结算。
        ValueProp props = DynamicVars.Damage.Props;
        decimal baseDamage = DynamicVars.Damage.BaseValue;

        decimal eAdd = Enchantment?.EnchantDamageAdditive(baseDamage, props) ?? 0m;
        decimal eMult = Enchantment?.EnchantDamageMultiplicative(baseDamage + eAdd, props) ?? 1m;
        if (eMult <= 0m) eMult = 1m;

        // 0.113 的 Hook.ModifyDamage 多一个 CardPlay? 参数（0.107 没有）。
#if BETA
        decimal addOnly = Hook.ModifyDamage(
            Owner.RunState, CombatState, target, Owner.Creature,
            baseDamage, props, this, cardPlay, ModifyDamageHookType.Additive,
            CardPreviewMode.None, out _);
#else
        decimal addOnly = Hook.ModifyDamage(
            Owner.RunState, CombatState, target, Owner.Creature,
            baseDamage, props, this, ModifyDamageHookType.Additive,
            CardPreviewMode.None, out _);
#endif

        decimal pAdd = addOnly - (baseDamage + eAdd);
        decimal perX = (baseDamage + eAdd) * eMult + pAdd;
        decimal raw = (perX * x - pAdd) / eMult - eAdd;

        await Attack(raw, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithCastEffect(Fx.HolySmite, Fx.Hit, target)
            .Execute(choiceContext);
    }

    /// <summary>自己回合开始清零「本回合已打出的非至圣斩攻击牌」计数。</summary>
    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner is { } owner && participants.Contains(owner.Creature))
        {
            _attacksThisTurn = 0;
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        try
        {
            if (Owner is not { } owner) return;
            if (cardPlay.Card.Owner != owner) return;
            if (cardPlay.Card.Type != CardType.Attack) return;
            if (cardPlay.Card is HolySmite) return;
            if (!CombatManager.Instance.IsInProgress) return;

            _attacksThisTurn++;
            if (_attacksThisTurn % 2 != 0) return;

            await AutoPlayFromAnywhereAsync(choiceContext);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] HolySmite auto-play failed: {e.Message}");
        }
    }

    /// <summary>无论何处自动打出（正在结算中/本体牌组则跳过），照「还击」的写法。</summary>
    private async Task AutoPlayFromAnywhereAsync(PlayerChoiceContext choiceContext)
    {
        if (Pile is { } pile && (pile.Type == PileType.Play || pile.Type == PileType.Deck)) return;

        if (Pile != null)
        {
            await CardPileCmd.Add(this, PileType.Play);
        }

        await CardCmd.AutoPlay(choiceContext, this, null);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);
}
